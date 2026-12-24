#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."

dotnet build resilience/circuit-breaker/CircuitBreakerDemo.csproj -c Release --warnaserror
dotnet run --no-build -c Release --project resilience/circuit-breaker/CircuitBreakerDemo.csproj

dotnet build resilience/circuit-breaker-downstream/CircuitBreakerDemo.Downstream.csproj -c Release --warnaserror

dotnet build tests/resilience/circuit-breaker/CircuitBreakerDemo.Tests.csproj -c Release --warnaserror
dotnet test tests/resilience/circuit-breaker/CircuitBreakerDemo.Tests.csproj -c Release --no-build --verbosity normal

dotnet build benchmarks/resilience/circuit-breaker/CircuitBreakerDemo.Benchmarks.csproj -c Release --warnaserror
dotnet run --no-build -c Release --project benchmarks/resilience/circuit-breaker/CircuitBreakerDemo.Benchmarks.csproj \
  | tee benchmarks/resilience/circuit-breaker/results.txt
