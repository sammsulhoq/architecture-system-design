using Microsoft.Extensions.Options;

namespace RateLimitingDemo.Api;

internal sealed class PartitionCleanupService
    : BackgroundService
{
    private readonly RateLimitPolicyRegistry _registry;

    private readonly RateLimitingOptions _options;

    private readonly ILogger<PartitionCleanupService> _logger;

    public PartitionCleanupService(
        RateLimitPolicyRegistry registry,
        IOptions<RateLimitingOptions> options,
        ILogger<PartitionCleanupService> logger)
    {
        _registry = registry;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(
            _options.CleanupIntervalSeconds);

        var minimumIdleTime = TimeSpan.FromSeconds(
            _options.MinimumIdleSeconds);

        using var timer = new PeriodicTimer(interval);

        _logger.LogInformation(
            "Partition cleanup started. " +
            "Interval: {Interval}s, minimum idle: {IdleTime}s",
            interval.TotalSeconds,
            minimumIdleTime.TotalSeconds);

        try
        {
            while (await timer.WaitForNextTickAsync(
                       stoppingToken))
            {
                foreach (var policy in _registry.Policies)
                {
                    var removed =
                        policy.Value.RemoveInactivePartitions(
                            minimumIdleTime);

                    if (removed > 0)
                    {
                        _logger.LogInformation(
                            "Policy {Policy}: removed {Count} " +
                            "inactive partitions",
                            policy.Key,
                            removed);
                    }
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Partition cleanup stopped");
        }
    }
}