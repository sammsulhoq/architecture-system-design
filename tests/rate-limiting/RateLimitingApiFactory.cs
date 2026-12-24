using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RateLimitingDemo;
using RateLimitingDemo.Api;

namespace RateLimitingDemo.Tests;

internal sealed class RateLimitingApiFactory
    : WebApplicationFactory<ApiAssemblyMarker>
{
    public ManualTimeProvider Clock { get; } = new();

    protected override void ConfigureWebHost(
        IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["RateLimiting:PermitLimit"] = "5",
                        ["RateLimiting:WindowSeconds"] = "10",

                        ["RateLimiting:TokenCapacity"] = "5",
                        ["RateLimiting:RefillTokens"] = "1",
                        ["RateLimiting:RefillPeriodSeconds"] = "2",

                        ["RateLimiting:CleanupIntervalSeconds"] = "3600",
                        ["RateLimiting:MinimumIdleSeconds"] = "60"
                    });
            });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();

            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}