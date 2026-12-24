using System.Net;
using CircuitBreakerDemo;
using Xunit;

namespace CircuitBreakerDemo.Tests;

public sealed class HttpIntegrationTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<CancellationToken, Task<HttpResponseMessage>> _send;
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);

        public RecordingHandler(Func<CancellationToken, Task<HttpResponseMessage>> send)
            => _send = send;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            return _send(cancellationToken);
        }
    }

    private static HttpRequestMessage Request() =>
        new(HttpMethod.Get, "http://localhost/products");

    private static CircuitBreaker NewBreaker(ManualTimeProvider? clock = null) =>
        new(new CircuitBreakerOptions
        {
            FailureThreshold = 1,
            OpenDuration = TimeSpan.FromSeconds(10),
            ShouldHandleException = ex => ex is HttpRequestException or TimeoutException
        }, clock);

    [Theory]
    [InlineData(408)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task TransientHttpStatusesOpenCircuitAndPreventNextSend(int status)
    {
        using var handler = new RecordingHandler(_ =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)));
        using var client = new HttpClient(handler, disposeHandler: false);
        var breaker = NewBreaker();
        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        using var first = Request();
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() =>
            protectedClient.SendAsync(first));
        Assert.Equal((HttpStatusCode)status, failure.StatusCode.GetValueOrDefault());
        Assert.Equal(CircuitState.Open, breaker.State);

        using var second = Request();
        await Assert.ThrowsAsync<CircuitOpenException>(() => protectedClient.SendAsync(second));
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(400)]
    [InlineData(404)]
    public async Task NonTransientHttpStatusesAreReturned(int status)
    {
        using var handler = new RecordingHandler(_ =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)));
        using var client = new HttpClient(handler, disposeHandler: false);
        var breaker = NewBreaker();
        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        using var request = Request();
        using var response = await protectedClient.SendAsync(request);

        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(1L, breaker.GetStatistics().SuccessfulOperations);
    }

    [Fact]
    public async Task TransportFailureOpensCircuit()
    {
        using var handler = new RecordingHandler(_ =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("network failure")));
        using var client = new HttpClient(handler, disposeHandler: false);
        var breaker = NewBreaker();
        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        using var request = Request();
        await Assert.ThrowsAsync<HttpRequestException>(() => protectedClient.SendAsync(request));
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public async Task NonCallerCancellationIsClassifiedAsTimeout()
    {
        using var handler = new RecordingHandler(_ =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("timeout")));
        using var client = new HttpClient(handler, disposeHandler: false);
        var breaker = NewBreaker();
        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        using var request = Request();
        await Assert.ThrowsAsync<TimeoutException>(() => protectedClient.SendAsync(request));
        Assert.Equal(CircuitState.Open, breaker.State);
    }

    [Fact]
    public async Task CallerCancellationDoesNotOpenCircuit()
    {
        using var source = new CancellationTokenSource();
        using var handler = new RecordingHandler(token =>
        {
            source.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(token);
        });
        using var client = new HttpClient(handler, disposeHandler: false);
        var breaker = NewBreaker();
        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        using var request = Request();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            protectedClient.SendAsync(request, source.Token));
        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(1L, breaker.GetStatistics().IgnoredOperations);
    }

    [Fact]
    public async Task RecoveredDependencyClosesCircuit()
    {
        var clock = new ManualTimeProvider();
        var status = HttpStatusCode.ServiceUnavailable;
        using var handler = new RecordingHandler(_ =>
            Task.FromResult(new HttpResponseMessage(status)));
        using var client = new HttpClient(handler, disposeHandler: false);
        var breaker = NewBreaker(clock);
        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        using var first = Request();
        await Assert.ThrowsAsync<HttpRequestException>(() => protectedClient.SendAsync(first));
        status = HttpStatusCode.OK;
        clock.Advance(TimeSpan.FromSeconds(10));

        using var second = Request();
        using var response = await protectedClient.SendAsync(second);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CircuitState.Closed, breaker.State);
        Assert.Equal(2, handler.Calls);
    }
}
