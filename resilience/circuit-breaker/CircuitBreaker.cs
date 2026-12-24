namespace CircuitBreakerDemo;

internal sealed class CircuitBreaker
{
    private readonly object _gate = new();
    private readonly CircuitBreakerOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly Queue<CompletedOutcome> _outcomes = new();

    private CircuitState _state = CircuitState.Closed;

    // A new generation is created at each state transition. Completions
    // admitted by an older generation contribute metrics, not state.
    private object _generation = new();
    private bool _probeInFlight;
    private int _consecutiveFailures;
    private int _recoverySuccesses;
    private int _windowFailures;
    private long _openedTimestamp;

    private long _started;
    private long _succeeded;
    private long _failed;
    private long _ignored;
    private long _rejectedOpen;
    private long _rejectedHalfOpen;
    private long _inFlight;
    private long _openTransitions;
    private long _halfOpenTransitions;
    private long _closeTransitions;
    private long _staleCompletions;
    private long _classifierErrors;

    public CircuitState State { get { lock (_gate) return _state; } }
    public int ConsecutiveFailures { get { lock (_gate) return _consecutiveFailures; } }
    public int RecoverySuccesses { get { lock (_gate) return _recoverySuccesses; } }
    public int FailureThreshold => _options.FailureThreshold;
    public TimeSpan OpenDuration => _options.OpenDuration;

    public CircuitBreaker(int failureThreshold, TimeSpan openDuration,
        TimeProvider? timeProvider = null)
        : this(new CircuitBreakerOptions
        {
            FailureThreshold = failureThreshold,
            OpenDuration = openDuration
        }, timeProvider)
    {
    }

    public CircuitBreaker(CircuitBreakerOptions options,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public T Execute<T>(Func<T> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var admission = Enter();

        T result;
        try
        {
            result = operation();
        }
        catch (Exception exception)
        {
            CompleteException(admission, exception, CancellationToken.None);
            throw;
        }

        Complete(admission, Outcome.Success);
        return result;
    }

    public async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        var admission = Enter();

        T result;
        try
        {
            result = await operation(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            CompleteException(admission, exception, cancellationToken);
            throw;
        }

        Complete(admission, Outcome.Success);
        return result;
    }

    public FailureWindowSnapshot GetFailureWindowSnapshot()
    {
        lock (_gate)
        {
            PruneExpiredOutcomes(_timeProvider.GetTimestamp());
            return new FailureWindowSnapshot(_outcomes.Count, _windowFailures);
        }
    }

    public CircuitBreakerStatistics GetStatistics()
    {
        lock (_gate)
        {
            return new CircuitBreakerStatistics(
                _state, _started, _succeeded, _failed, _ignored,
                _rejectedOpen, _rejectedHalfOpen, _inFlight, _openTransitions,
                _halfOpenTransitions, _closeTransitions, _staleCompletions,
                _classifierErrors, _consecutiveFailures, _recoverySuccesses);
        }
    }

    private Admission Enter()
    {
        lock (_gate)
        {
            if (_state == CircuitState.Open)
            {
                var elapsed = _timeProvider.GetElapsedTime(_openedTimestamp);
                if (elapsed < _options.OpenDuration)
                {
                    _rejectedOpen++;
                    throw new CircuitOpenException(
                        CircuitState.Open, _options.OpenDuration - elapsed);
                }

                TransitionTo(CircuitState.HalfOpen);
                _halfOpenTransitions++;
                _recoverySuccesses = 0;
            }

            if (_state == CircuitState.HalfOpen)
            {
                if (_probeInFlight)
                {
                    _rejectedHalfOpen++;
                    // An in-flight probe has no knowable completion time.
                    throw new CircuitOpenException(CircuitState.HalfOpen, TimeSpan.Zero);
                }

                _probeInFlight = true;
            }

            _started++;
            _inFlight++;
            return new Admission(_generation, _state);
        }
    }

    private void CompleteException(Admission admission, Exception exception,
        CancellationToken callerToken)
    {
        var outcome = Outcome.Ignored;
        var classifierError = false;

        // A caller-requested cancellation is never a dependency failure.
        if (!(exception is OperationCanceledException &&
              callerToken.IsCancellationRequested))
        {
            try
            {
                outcome = _options.ShouldHandleException(exception)
                    ? Outcome.Failure : Outcome.Ignored;
            }
            catch
            {
                // A faulty classifier must not strand a probe or replace
                // the original downstream exception.
                classifierError = true;
            }
        }

        Complete(admission, outcome, classifierError);
    }

    private void Complete(Admission admission, Outcome outcome,
        bool classifierError = false)
    {
        lock (_gate)
        {
            _inFlight--;
            if (classifierError) _classifierErrors++;

            switch (outcome)
            {
                case Outcome.Success: _succeeded++; break;
                case Outcome.Failure: _failed++; break;
                case Outcome.Ignored: _ignored++; break;
            }

            if (!ReferenceEquals(admission.Generation, _generation))
            {
                _staleCompletions++;
                return;
            }

            if (admission.State == CircuitState.HalfOpen)
            {
                _probeInFlight = false;

                if (outcome == Outcome.Failure)
                {
                    OpenCircuit();
                }
                else if (outcome == Outcome.Success)
                {
                    _consecutiveFailures = 0;
                    if (++_recoverySuccesses >= _options.RecoverySuccessThreshold)
                        CloseCircuit();
                }

                // Ignored outcomes neither advance nor discard recovery progress.
                return;
            }

            if (outcome == Outcome.Ignored) return;

            var failed = outcome == Outcome.Failure;
            if (failed)
            {
                if (_consecutiveFailures < int.MaxValue) _consecutiveFailures++;
            }
            else
            {
                _consecutiveFailures = 0;
            }

            if (_options.FailureDetectionMode == FailureDetectionMode.ConsecutiveFailures)
            {
                if (_consecutiveFailures >= _options.FailureThreshold) OpenCircuit();
            }
            else
            {
                RecordWindowOutcome(failed);
            }
        }
    }

    private void RecordWindowOutcome(bool failed)
    {
        var now = _timeProvider.GetTimestamp();
        PruneExpiredOutcomes(now);
        _outcomes.Enqueue(new CompletedOutcome(now, failed));
        if (failed) _windowFailures++;

        if (_outcomes.Count >= _options.MinimumThroughput &&
            (decimal)_windowFailures >= _options.FailureRatioThreshold * _outcomes.Count)
            OpenCircuit();
    }

    private void PruneExpiredOutcomes(long now)
    {
        while (_outcomes.TryPeek(out var oldest) &&
               _timeProvider.GetElapsedTime(oldest.Timestamp, now) >= _options.SamplingWindow)
        {
            _outcomes.Dequeue();
            if (oldest.Failed) _windowFailures--;
        }
    }

    private void TransitionTo(CircuitState state)
    {
        _state = state;
        _generation = new object();
        _probeInFlight = false;
    }

    private void OpenCircuit()
    {
        TransitionTo(CircuitState.Open);
        _openTransitions++;
        _openedTimestamp = _timeProvider.GetTimestamp();
        _recoverySuccesses = 0;
        ClearFailureWindow();
    }

    private void CloseCircuit()
    {
        TransitionTo(CircuitState.Closed);
        _closeTransitions++;
        _consecutiveFailures = 0;
        _recoverySuccesses = 0;
        ClearFailureWindow();
    }

    private void ClearFailureWindow()
    {
        _outcomes.Clear();
        _windowFailures = 0;
    }

    private enum Outcome { Success, Failure, Ignored }
    private readonly record struct Admission(object Generation, CircuitState State);
    private readonly record struct CompletedOutcome(long Timestamp, bool Failed);
}
