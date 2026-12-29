using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Primitives;

namespace Portfolio.Api.Administration;

public static class AdminProxySecurity
{
    public const string AuthenticationHeader = "X-Portfolio-Admin-Proxy";
    public const string ExternalOriginHeader = "X-Portfolio-External-Origin";

    public static void UseAdminProxySecurity(
        this WebApplication app,
        AdminOptions options,
        AdminAvailability availability)
    {
        if (!options.HostedMode)
        {
            return;
        }

        app.Use(async (context, next) =>
        {
            if (!IsPrivateTransportPath(context.Request.Path))
            {
                await next(context);
                return;
            }

            if (!availability.IsAvailable ||
                !HasSingleExactValue(
                    context.Request.Headers[ExternalOriginHeader],
                    options.FrontendOrigin) ||
                !HasValidSecret(
                    context.Request.Headers[AuthenticationHeader],
                    options.ProxySharedSecret))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.Headers.CacheControl = "no-store";
                return;
            }

            context.Request.Headers.Remove("Forwarded");
            context.Request.Headers.Remove("X-Forwarded-For");
            context.Request.Headers.Remove("X-Forwarded-Host");
            context.Request.Headers.Remove("X-Forwarded-Proto");
            var external = new Uri(options.FrontendOrigin!, UriKind.Absolute);
            context.Request.Scheme = external.Scheme;
            // Preserve explicit non-default ports without inserting the scheme's default port.
            context.Request.Host = HostString.FromUriComponent(external.Authority);
            await next(context);
        });
    }

    private static bool IsPrivateTransportPath(PathString path) =>
        path.StartsWithSegments("/api/admin") ||
        string.Equals(path.Value, "/signin-github", StringComparison.Ordinal);

    private static bool HasSingleExactValue(StringValues values, string? expected) =>
        expected is not null &&
        values.Count == 1 &&
        string.Equals(values[0], expected, StringComparison.Ordinal);

    private static bool HasValidSecret(StringValues values, string? expected)
    {
        var actual = values.Count == 1 ? values[0] : null;
        if (string.IsNullOrEmpty(actual) || string.IsNullOrEmpty(expected))
        {
            return false;
        }

        var actualBytes = Encoding.UTF8.GetBytes(actual);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        return actualBytes.Length == expectedBytes.Length &&
            CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }
}
