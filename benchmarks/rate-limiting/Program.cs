using System.Runtime.InteropServices;
using RateLimitingDemo.Benchmarks;

Console.WriteLine(
    "RATE LIMITING COMPARATIVE BENCHMARK");

Console.WriteLine(new string('=', 90));

Console.WriteLine(
    $"Runtime            : " +
    $"{RuntimeInformation.FrameworkDescription}");

Console.WriteLine(
    $"Operating system   : " +
    $"{RuntimeInformation.OSDescription}");

Console.WriteLine(
    $"Architecture       : " +
    $"{RuntimeInformation.ProcessArchitecture}");

Console.WriteLine(
    $"Logical processors : " +
    $"{Environment.ProcessorCount}");

Console.WriteLine(
    $"Timestamp (UTC)    : {DateTime.UtcNow:O}");

Console.WriteLine(
    $"Permit limit       : " +
    $"{RateLimiterBenchmarkFactory.PermitLimit}");

Console.WriteLine(
    $"Window             : " +
    $"{RateLimiterBenchmarkFactory.Window.TotalSeconds} seconds");

Console.WriteLine(
    "Token Bucket refill: 10 tokens/second");

WorkloadBenchmark.Run();

MemoryBenchmark.Run();

Console.WriteLine(
    "\nAll benchmarks completed successfully.");