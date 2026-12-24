using System.Globalization;

namespace RateLimitingDemo.Api;

internal static class RateLimitEndpoints
{
    public static IResult GetProducts(
        string policy,
        HttpContext context,
        RateLimitPolicyRegistry registry)
    {
        context.Response.Headers["Cache-Control"] =
            "no-store";

        if (!DemoClientIdentity.TryGetClientId(
                context,
                out var clientId))
        {
            return Unauthorized(context);
        }

        if (!registry.TryGetPolicy(
                policy,
                out var limiter) ||
            limiter is null)
        {
            return Results.NotFound(new
            {
                error = "Unknown rate-limiting policy",
                policy
            });
        }

        var decision =
            limiter.TryAcquire(clientId);

        context.Response.Headers[
            "X-RateLimit-Remaining"] =
                decision.RemainingPermits.ToString(
                    CultureInfo.InvariantCulture);

        context.Response.Headers[
            "X-RateLimit-Policy"] = policy;

        if (!decision.IsAllowed)
        {
            var retryAfter =
                decision.RetryAfter ??
                TimeSpan.FromSeconds(1);

            var retrySeconds = Math.Max(
                1L,
                (long)Math.Ceiling(
                    retryAfter.TotalSeconds));

            context.Response.Headers[
                "Retry-After"] =
                    retrySeconds.ToString(
                        CultureInfo.InvariantCulture);

            return Results.Json(
                new
                {
                    error = "Too many requests",
                    policy,
                    retryAfterSeconds = retrySeconds
                },
                statusCode:
                    StatusCodes.Status429TooManyRequests);
        }

        return Results.Ok(new
        {
            clientId,
            policy,
            remainingPermits =
                decision.RemainingPermits,

            products = new[]
            {
                new
                {
                    id = 101,
                    name = "Mechanical Keyboard"
                },
                new
                {
                    id = 102,
                    name = "USB-C Docking Station"
                },
                new
                {
                    id = 103,
                    name = "Wireless Mouse"
                }
            }
        });
    }

    public static IResult GetStatistics(
        HttpContext context,
        RateLimitPolicyRegistry registry)
    {
        context.Response.Headers["Cache-Control"] =
            "no-store";

        if (!DemoClientIdentity.IsAdministrator(context))
        {
            return Unauthorized(context);
        }

        return Results.Ok(
            registry.GetStatistics());
    }

    private static IResult Unauthorized(
        HttpContext context)
    {
        context.Response.Headers["WWW-Authenticate"] =
            "ApiKey realm=\"rate-limiting-demo\"";

        return Results.Unauthorized();
    }
}