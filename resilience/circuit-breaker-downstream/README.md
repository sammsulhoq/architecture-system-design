# Circuit Breaker Downstream HTTP Simulator

A small ASP.NET Core companion application for the
[SD-007 Circuit Breaker demonstration](../circuit-breaker/).

The service intentionally exposes an unauthenticated state-control endpoint
and binds to loopback at `http://127.0.0.1:5091`. It is for local testing only;
do not expose it to a public network.

## Run

From the repository root:

```bash
dotnet run --project resilience/circuit-breaker-downstream/CircuitBreakerDemo.Downstream.csproj
```

## Endpoints

| Method | Path | Behaviour |
|---|---|---|
| GET | /health | Returns the current simulated state |
| GET | /products | Returns HTTP 200 or HTTP 503 according to state |
| GET | /stats | Returns total product-endpoint calls |
| POST | /admin/state/healthy | Enables successful product responses |
| POST | /admin/state/unhealthy | Simulates a downstream outage |

## Manual Demonstration

```bash
curl -i http://127.0.0.1:5091/products

curl -i -X POST http://127.0.0.1:5091/admin/state/unhealthy

curl -i http://127.0.0.1:5091/products

curl -i -X POST http://127.0.0.1:5091/admin/state/healthy

curl -i http://127.0.0.1:5091/stats
```

## Run the Protected HTTP Client

With the downstream simulator running, open a second terminal:

```bash
dotnet run --project resilience/circuit-breaker/CircuitBreakerDemo.csproj -- --http
```

The client exercises healthy requests, a simulated HTTP 503 outage,
local circuit rejection, recovery and two successful Half-Open probes.
It returns the downstream simulator to healthy state at the end.

The simulator holds state and counters in memory. Restarting the process
resets them. It does not implement persistent data, authentication or
production health checks.
