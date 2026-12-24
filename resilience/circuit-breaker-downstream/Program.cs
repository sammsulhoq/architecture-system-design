var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var unhealthy = 0;
long requests = 0;

app.MapGet("/health", () => Results.Ok(new
{
    state = Volatile.Read(ref unhealthy) == 1 ? "unhealthy" : "healthy"
}));

app.MapGet("/products", IResult () =>
{
    Interlocked.Increment(ref requests);

    if (Volatile.Read(ref unhealthy) == 1)
        return Results.Json(new { error = "Simulated outage" }, statusCode: 503);

    return Results.Ok(new[] { new { id = 101, name = "Mechanical Keyboard" } });
});

app.MapGet("/stats", () => Results.Ok(new
{
    productRequests = Interlocked.Read(ref requests)
}));

// Deliberately unauthenticated LOCAL DEMONSTRATION control endpoint.
app.MapPost("/admin/state/{state}", IResult (string state) =>
{
    if (state is not ("healthy" or "unhealthy"))
        return Results.BadRequest(new { error = "Unknown state" });

    Volatile.Write(ref unhealthy, state == "unhealthy" ? 1 : 0);
    return Results.Ok(new { state });
});

app.Run("http://127.0.0.1:5091");
