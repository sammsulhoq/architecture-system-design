using System.Net;

namespace CircuitBreakerDemo;

internal static class HttpCircuitDemo
{
    public static async Task RunAsync()
    {
        // Loopback-only companion service. No external data or credentials.
        using var client = new HttpClient
        {
            BaseAddress = new Uri("http://127.0.0.1:5091"),
            Timeout = TimeSpan.FromSeconds(3)
        };

        var clock = new ManualTimeProvider();
        var breaker = new CircuitBreaker(new CircuitBreakerOptions
        {
            FailureThreshold = 2,
            OpenDuration = TimeSpan.FromSeconds(5),
            RecoverySuccessThreshold = 2,
            ShouldHandleException = ex => ex is HttpRequestException or TimeoutException
        }, clock);

        var protectedClient = new CircuitBreakingHttpClient(client, breaker);

        await SetHealthAsync(client, "healthy");

        try
        {
            await VerifySuccessAsync(protectedClient);

            await SetHealthAsync(client, "unhealthy");

            for (var i = 0; i < 2; i++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "/products");
                try
                {
                    using var response = await protectedClient.SendAsync(request);
                    throw new InvalidOperationException("Expected HTTP 503.");
                }
                catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable)
                {
                    Console.WriteLine("PASS: HTTP 503 classified as downstream failure");
                }
            }

            if (breaker.State != CircuitState.Open)
                throw new InvalidOperationException("Expected open circuit.");

            using (var request = new HttpRequestMessage(HttpMethod.Get, "/products"))
            {
                try
                {
                    using var response = await protectedClient.SendAsync(request);
                    throw new InvalidOperationException("Expected local rejection.");
                }
                catch (CircuitOpenException)
                {
                    Console.WriteLine("PASS: Open circuit rejects HTTP call locally");
                }
            }

            await SetHealthAsync(client, "healthy");
            clock.Advance(TimeSpan.FromSeconds(5));
            await VerifySuccessAsync(protectedClient);
            if (breaker.State != CircuitState.HalfOpen)
                throw new InvalidOperationException("Expected Half-Open after first probe.");

            await VerifySuccessAsync(protectedClient);
            if (breaker.State != CircuitState.Closed)
                throw new InvalidOperationException("Expected closed circuit.");

            Console.WriteLine("PASS: Two successful HTTP recovery probes close circuit");
            Console.WriteLine(breaker.GetStatistics());
            Console.WriteLine("HTTP integration validations passed.");
        }
        finally
        {
            await SetHealthAsync(client, "healthy");
        }
    }

    private static async Task SetHealthAsync(HttpClient client, string state)
    {
        using var response = await client.PostAsync($"/admin/state/{state}", null);
        response.EnsureSuccessStatusCode();
    }

    private static async Task VerifySuccessAsync(CircuitBreakingHttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/products");
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        Console.WriteLine("PASS: HTTP 200 received");
    }
}
