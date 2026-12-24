using RateLimitingDemo.Api;

var builder = WebApplication.CreateBuilder(args);

// Configuration and startup validation.

builder.Services
    .AddOptions<RateLimitingOptions>()
    .BindConfiguration("RateLimiting")
    .Validate(options =>
        options.PermitLimit > 0 &&
        options.WindowSeconds > 0 &&
        options.TokenCapacity > 0 &&
        options.RefillTokens > 0 &&
        options.RefillPeriodSeconds > 0 &&
        options.CleanupIntervalSeconds > 0 &&
        options.MinimumIdleSeconds > 0,
        "All rate-limiting configuration values " +
        "must be positive.")
    .ValidateOnStart();

// Shared application services.

builder.Services.AddSingleton<TimeProvider>(
    TimeProvider.System);

builder.Services.AddSingleton<RateLimitPolicyRegistry>();

builder.Services.AddHostedService<
    PartitionCleanupService>();

var app = builder.Build();

// Public discovery endpoint.

app.MapGet("/", () => Results.Ok(new
{
    application = "Rate Limiting Architecture Demo",
    status = "running",

    policies = new[]
    {
        "fixed-window",
        "sliding-window-log",
        "sliding-window-counter",
        "token-bucket"
    },

    endpoints = new
    {
        products = "/api/{policy}/products",
        statistics = "/admin/statistics",
        health = "/health"
    }
}));

app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTimeOffset.UtcNow
}));

// Rate-limited business endpoint.

app.MapGet(
    "/api/{policy}/products",
    RateLimitEndpoints.GetProducts);

// Administrative observability endpoint.

app.MapGet(
    "/admin/statistics",
    RateLimitEndpoints.GetStatistics);

app.Run();

// Allows API integration testing in the next phase.

public partial class Program
{
}