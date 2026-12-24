using System.Net;
using System.Text.Json;
using Xunit;

namespace RateLimitingDemo.Tests;

public sealed class ApiIntegrationTests
{
    private const string ClientAKey =
        "demo-client-a-key";

    private const string ClientBKey =
        "demo-client-b-key";

    private const string AdminKey =
        "demo-admin-key";

    public static IEnumerable<object[]> Policies =>
        new[]
        {
            new object[] { "fixed-window" },
            new object[] { "sliding-window-log" },
            new object[] { "sliding-window-counter" },
            new object[] { "token-bucket" }
        };

    [Fact]
    public async Task HealthEndpointShouldReturnSuccess()
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        using var response =
            await client.GetAsync(
                "/health",
                CancellationToken.None);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task InvalidCredentialsShouldBeRejected()
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        const string path =
            "/api/fixed-window/products";

        using var missingKey =
            await SendAsync(client, path);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            missingKey.StatusCode);

        using var invalidKey =
            await SendAsync(
                client,
                path,
                "invalid-key");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            invalidKey.StatusCode);

        using var adminOnClientEndpoint =
            await SendAsync(
                client,
                path,
                AdminKey);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            adminOnClientEndpoint.StatusCode);
    }

    [Fact]
    public async Task UnknownPolicyShouldReturnNotFound()
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        using var response = await SendAsync(
            client,
            "/api/unknown-policy/products",
            ClientAKey);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Policies))]
    public async Task PolicyShouldEnforceQuotaAndReturnHeaders(
        string policy)
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        var path = $"/api/{policy}/products";

        for (var i = 0; i < 5; i++)
        {
            using var response = await SendAsync(
                client, path, ClientAKey);

            Assert.Equal(
                HttpStatusCode.OK,
                response.StatusCode);

            Assert.Equal(
                (4 - i).ToString(),
                Assert.Single(
                    response.Headers.GetValues(
                        "X-RateLimit-Remaining")));

            Assert.Equal(
                policy,
                Assert.Single(
                    response.Headers.GetValues(
                        "X-RateLimit-Policy")));
        }

        using var rejected = await SendAsync(
            client, path, ClientAKey);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.Equal(
            "0",
            Assert.Single(
                rejected.Headers.GetValues(
                    "X-RateLimit-Remaining")));

        Assert.NotNull(rejected.Headers.RetryAfter);

        Assert.NotNull(
            rejected.Headers.RetryAfter!.Delta);

        Assert.True(
            rejected.Headers.RetryAfter.Delta.Value >
            TimeSpan.Zero);
    }

    [Theory]
    [MemberData(nameof(Policies))]
    public async Task ClientQuotasShouldBeIsolated(
        string policy)
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        var path = $"/api/{policy}/products";

        for (var i = 0; i < 5; i++)
        {
            using var response = await SendAsync(
                client, path, ClientAKey);

            Assert.Equal(
                HttpStatusCode.OK,
                response.StatusCode);
        }

        using var rejected = await SendAsync(
            client, path, ClientAKey);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        using var secondClient = await SendAsync(
            client, path, ClientBKey);

        Assert.Equal(
            HttpStatusCode.OK,
            secondClient.StatusCode);

        Assert.Equal(
            "4",
            Assert.Single(
                secondClient.Headers.GetValues(
                    "X-RateLimit-Remaining")));
    }

    [Theory]
    [MemberData(nameof(Policies))]
    public async Task QuotaShouldRecoverAfterRetryDuration(
        string policy)
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        var path = $"/api/{policy}/products";

        for (var i = 0; i < 5; i++)
        {
            using var response = await SendAsync(
                client, path, ClientAKey);

            Assert.Equal(
                HttpStatusCode.OK,
                response.StatusCode);
        }

        using var rejected = await SendAsync(
            client, path, ClientAKey);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        var retryDuration = policy switch
        {
            "fixed-window" =>
                TimeSpan.FromSeconds(10),

            "sliding-window-log" =>
                TimeSpan.FromSeconds(10),

            "sliding-window-counter" =>
                TimeSpan.FromSeconds(12),

            "token-bucket" =>
                TimeSpan.FromSeconds(2),

            _ => throw new InvalidOperationException()
        };

        Assert.Equal(
            retryDuration,
            rejected.Headers.RetryAfter?.Delta
                ?? TimeSpan.Zero);

        factory.Clock.Advance(retryDuration);

        using var recovered = await SendAsync(
            client, path, ClientAKey);

        Assert.Equal(
            HttpStatusCode.OK,
            recovered.StatusCode);
    }

    [Fact]
    public async Task PolicyQuotasShouldBeIndependent()
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            using var response = await SendAsync(
                client,
                "/api/fixed-window/products",
                ClientAKey);

            Assert.Equal(
                HttpStatusCode.OK,
                response.StatusCode);
        }

        using var rejected = await SendAsync(
            client,
            "/api/fixed-window/products",
            ClientAKey);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        using var tokenBucket = await SendAsync(
            client,
            "/api/token-bucket/products",
            ClientAKey);

        Assert.Equal(
            HttpStatusCode.OK,
            tokenBucket.StatusCode);

        Assert.Equal(
            "4",
            Assert.Single(
                tokenBucket.Headers.GetValues(
                    "X-RateLimit-Remaining")));
    }

    [Fact]
    public async Task StatisticsShouldRequireAdminAndReportTraffic()
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        const string path =
            "/api/fixed-window/products";

        for (var i = 0; i < 7; i++)
        {
            using var response = await SendAsync(
                client, path, ClientAKey);
        }

        using var anonymous = await SendAsync(
            client,
            "/admin/statistics");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            anonymous.StatusCode);

        using var unauthorized = await SendAsync(
            client,
            "/admin/statistics",
            ClientAKey);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            unauthorized.StatusCode);

        using var authorized = await SendAsync(
            client,
            "/admin/statistics",
            AdminKey);

        Assert.Equal(
            HttpStatusCode.OK,
            authorized.StatusCode);

        var json = await authorized.Content
            .ReadAsStringAsync(CancellationToken.None);

        using var document = JsonDocument.Parse(json);

        var statistics = document.RootElement
            .GetProperty("fixed-window");

        Assert.Equal(
            5L,
            statistics.GetProperty(
                "allowedRequests").GetInt64());

        Assert.Equal(
            2L,
            statistics.GetProperty(
                "rejectedRequests").GetInt64());

        Assert.Equal(
            7L,
            statistics.GetProperty(
                "totalRequests").GetInt64());

        Assert.Equal(
            1,
            statistics.GetProperty(
                "activePartitions").GetInt32());
    }

    [Fact]
    public async Task ConcurrentHttpRequestsShouldRespectQuota()
    {
        using var factory = new RateLimitingApiFactory();

        using var client = factory.CreateClient();

        var tasks = Enumerable.Range(0, 50)
            .Select(_ => SendAsync(
                client,
                "/api/token-bucket/products",
                ClientAKey))
            .ToArray();

        var responses = await Task.WhenAll(tasks);

        try
        {
            var accepted = responses.Count(response =>
                response.StatusCode ==
                HttpStatusCode.OK);

            var rejected = responses.Count(response =>
                response.StatusCode ==
                HttpStatusCode.TooManyRequests);

            Assert.Equal(5, accepted);
            Assert.Equal(45, rejected);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string path,
        string? apiKey = null)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, path);

        if (apiKey is not null)
        {
            request.Headers.Add("X-Api-Key", apiKey);
        }

        return await client.SendAsync(
            request,
            CancellationToken.None);
    }
}