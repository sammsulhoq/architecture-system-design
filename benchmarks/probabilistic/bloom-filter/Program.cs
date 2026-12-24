using System.Runtime.InteropServices;
using BloomFilterDemo.Benchmarks;

Console.WriteLine("BLOOM FILTER PERFORMANCE BENCHMARK");
Console.WriteLine(new string('=', 82));

Console.WriteLine(
    $"Runtime            : {RuntimeInformation.FrameworkDescription}");

Console.WriteLine(
    $"Operating system   : {RuntimeInformation.OSDescription}");

Console.WriteLine(
    $"Architecture       : {RuntimeInformation.ProcessArchitecture}");

Console.WriteLine(
    $"Logical processors : {Environment.ProcessorCount}");

Console.WriteLine(
    $"Timestamp (UTC)    : {DateTime.UtcNow:O}");

MembershipBenchmark.Run();

SaturationBenchmark.Run();

DatabaseBenchmark.Run();

Console.WriteLine("\nAll benchmarks completed.");