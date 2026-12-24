namespace RateLimitingDemo.Api;

internal static class DemoClientIdentity
{
    public const string HeaderName = "X-Api-Key";

    private const string AdminKey = "demo-admin-key";

    private static readonly Dictionary<string, string> Clients =
        new(StringComparer.Ordinal)
        {
            ["demo-client-a-key"] = "client-a",
            ["demo-client-b-key"] = "client-b"
        };

    public static bool TryGetClientId(
        HttpContext context,
        out string clientId)
    {
        clientId = string.Empty;

        if (!context.Request.Headers.TryGetValue(
                HeaderName,
                out var values) ||
            values.Count != 1)
        {
            return false;
        }

        var suppliedKey = values[0];

        if (string.IsNullOrWhiteSpace(suppliedKey))
        {
            return false;
        }

        if (!Clients.TryGetValue(
                suppliedKey,
                out var resolvedClient))
        {
            return false;
        }

        clientId = resolvedClient;

        return true;
    }

    public static bool IsAdministrator(
        HttpContext context)
    {
        return context.Request.Headers.TryGetValue(
                   HeaderName,
                   out var values) &&
               values.Count == 1 &&
               string.Equals(
                   values[0],
                   AdminKey,
                   StringComparison.Ordinal);
    }
}