using System.Net;

namespace CircuitBreakerDemo;

internal sealed class CircuitBreakingHttpClient
{
    private readonly HttpClient _client;
    private readonly CircuitBreaker _breaker;

    public CircuitBreakingHttpClient(HttpClient client, CircuitBreaker breaker)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(breaker);
        _client = client;
        _breaker = breaker;
    }

    // The caller owns the request and successful/non-transient response.
    // This adapter neither retries nor disposes the supplied HttpClient.
    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _breaker.ExecuteAsync(async token =>
        {
            HttpResponseMessage response;
            try
            {
                response = await _client.SendAsync(
                    request, HttpCompletionOption.ResponseContentRead, token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
            {
                // HttpClient timeout: not a caller-requested cancellation.
                throw new TimeoutException("Downstream HTTP operation timed out.", ex);
            }

            if (!IsTransientFailure(response.StatusCode))
                return response;

            var status = response.StatusCode;
            response.Dispose();

            throw new HttpRequestException(
                $"Downstream returned HTTP {(int)status}.", null, status);
        }, cancellationToken);
    }

    public static bool IsTransientFailure(HttpStatusCode status)
    {
        return status == HttpStatusCode.RequestTimeout ||
               status == HttpStatusCode.TooManyRequests ||
               (int)status is >= 500 and <= 599;
    }
}
