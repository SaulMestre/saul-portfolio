using System.Threading.RateLimiting;

namespace Portfolio.Api.Security;

public static class PublicReadSecurity
{
    private const int MaximumBodyBytes = 64 * 1024;
    private const int ReadsPerPeer = 60;
    private const int GlobalReads = 600;

    public static void AddPublicReadSecurity(this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = MaximumBodyBytes);
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context => IsPublicRead(context)
                    ? Window("public-portfolio", GlobalReads)
                    : RateLimitPartition.GetNoLimiter("unrestricted-route")),
                PartitionedRateLimiter.Create<HttpContext, string>(context => IsPublicRead(context)
                    ? Window(context.Connection.RemoteIpAddress?.ToString() ?? "unknown-peer", ReadsPerPeer)
                    : RateLimitPartition.GetNoLimiter("unrestricted-route")));
        });
        var origins = builder.Configuration.GetSection("PublicPortfolio:AllowedOrigins").Get<string[]>()
            ?? [];
        builder.Services.AddCors(options => options.AddPolicy("PortfolioMcpBrowser", policy =>
            policy.WithOrigins(origins)
                .WithMethods("POST", "GET", "DELETE")
                .AllowAnyHeader()
                .WithExposedHeaders("Mcp-Session-Id", "MCP-Protocol-Version")));
        builder.Services.AddRequestTimeouts();
    }

    public static void UsePublicReadSecurity(this WebApplication app)
    {
        var hosts = app.Configuration.GetSection("PublicPortfolio:AllowedHosts").Get<string[]>()
            ?? ["localhost", "127.0.0.1", "[::1]", "::1"];
        var origins = app.Configuration.GetSection("PublicPortfolio:AllowedOrigins").Get<string[]>()
            ?? [];
        app.Use(async (context, next) =>
        {
            if (IsPublicRead(context))
            {
                var status = ValidateRequest(context.Request, hosts, origins);
                if (status != StatusCodes.Status200OK)
                {
                    context.Response.StatusCode = status;
                    return;
                }
            }

            await next(context);
        });
        app.UseWhen(context => context.Request.Path.StartsWithSegments("/mcp"),
            branch => branch.UseCors("PortfolioMcpBrowser"));
        app.UseRateLimiter();
        app.UseRequestTimeouts();
    }

    private static int ValidateRequest(HttpRequest request, string[] hosts, string[] origins)
    {
        if (!hosts.Contains(request.Host.Host, StringComparer.OrdinalIgnoreCase))
        {
            return StatusCodes.Status400BadRequest;
        }

        if (request.Headers.TryGetValue("Origin", out var origin) &&
            (origin.Count != 1 || !origins.Contains(origin.ToString(), StringComparer.Ordinal)))
        {
            return StatusCodes.Status403Forbidden;
        }

        return request.ContentLength > MaximumBodyBytes
            ? StatusCodes.Status413PayloadTooLarge
            : StatusCodes.Status200OK;
    }

    private static bool IsPublicRead(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/mcp") ||
        context.Request.Path.StartsWithSegments("/api/portfolio/projects") ||
        context.Request.Path.Equals("/api/portfolio/openapi.json");

    private static RateLimitPartition<string> Window(string partition, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
}
