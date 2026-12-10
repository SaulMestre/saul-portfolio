using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using Portfolio.Api.Security;

namespace Portfolio.Api.Administration;

public static class AdminRequestSecurity
{
    public const string AnonymousSignInRateLimitPolicy = "AdminAnonymousSignIn";
    public const string OwnerOperationRateLimitPolicy = "AdminOwnerOperations";
    public const string AntiforgeryHeaderName = "X-CSRF-TOKEN";
    public const int MaximumUploadEnvelopeBytes = 320 * 1024;
    private const int AnonymousSignInLimit = 10;
    private const int OwnerOperationLimit = 60;
    private const string CorsPolicyName = "PortfolioAdminBrowser";

    public static void AddAdminRequestSecurity(
        this WebApplicationBuilder builder,
        AdminOptions adminOptions)
    {
        builder.Services.AddAntiforgery(options => options.HeaderName = AntiforgeryHeaderName);
        builder.Services.AddRateLimiter(options =>
        {
            options.AddPolicy(AnonymousSignInRateLimitPolicy, context =>
                Window(context.Connection.RemoteIpAddress?.ToString() ?? "unknown-peer", AnonymousSignInLimit));
            options.AddPolicy(OwnerOperationRateLimitPolicy, context =>
                Window(GetOwnerPartition(context), OwnerOperationLimit));
        });

        if (adminOptions.GetAvailability().IsAvailable)
        {
            builder.Services.AddCors(options => options.AddPolicy(CorsPolicyName, policy =>
                policy.WithOrigins(adminOptions.FrontendOrigin!)
                    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                    .WithHeaders("Content-Type", AntiforgeryHeaderName, "Idempotency-Key")
                    .AllowCredentials()));
        }
    }

    public static void UseAdminRequestSecurity(
        this WebApplication app,
        AdminOptions adminOptions,
        AdminAvailability availability)
    {
        if (availability.IsAvailable)
        {
            app.UseWhen(context => context.Request.Path.StartsWithSegments("/api/admin"),
                branch => branch.UseCors(CorsPolicyName));
        }

        app.Use(async (context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments("/api/admin"))
            {
                await next(context);
                return;
            }

            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            if (!availability.IsAvailable)
            {
                await WriteFailureAsync(
                    context,
                    StatusCodes.Status503ServiceUnavailable,
                    availability.ReasonCode ?? AdminOptions.IncompleteConfigurationReasonCode);
                return;
            }

            var isUpload = HttpMethods.IsPost(context.Request.Method) &&
                context.Request.Path.Equals("/api/admin/knowledge/documents");
            var requestLimit = isUpload
                ? MaximumUploadEnvelopeBytes
                : PublicReadSecurity.MaximumBodyBytes;
            if (context.Request.ContentLength > requestLimit)
            {
                await WriteFailureAsync(context, StatusCodes.Status413PayloadTooLarge, "request_too_large");
                return;
            }

            if (isUpload)
            {
                var bodySizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (bodySizeFeature is { IsReadOnly: true })
                {
                    await WriteFailureAsync(context, StatusCodes.Status413PayloadTooLarge, "request_too_large");
                    return;
                }

                if (bodySizeFeature is not null)
                {
                    bodySizeFeature.MaxRequestBodySize = MaximumUploadEnvelopeBytes;
                }
            }

            if (IsMutation(context.Request.Method))
            {
                if (!HasExactOrigin(context.Request.Headers.Origin, adminOptions.FrontendOrigin))
                {
                    await WriteFailureAsync(context, StatusCodes.Status403Forbidden, "origin_rejected");
                    return;
                }

                try
                {
                    await context.RequestServices.GetRequiredService<IAntiforgery>()
                        .ValidateRequestAsync(context);
                }
                catch (AntiforgeryValidationException)
                {
                    await WriteFailureAsync(context, StatusCodes.Status403Forbidden, "csrf_rejected");
                    return;
                }
            }

            await next(context);
        });
    }

    public static bool HasExactOrigin(StringValues origins, string? expectedOrigin) =>
        !string.IsNullOrEmpty(expectedOrigin) &&
        origins.Count == 1 &&
        string.Equals(origins[0], expectedOrigin, StringComparison.Ordinal);

    private static string GetOwnerPartition(HttpContext context)
    {
        var ownerId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return ownerId is not null
            ? $"owner:{ownerId}"
            : $"peer:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown-peer"}";
    }

    private static bool IsMutation(string method) =>
        !HttpMethods.IsGet(method) &&
        !HttpMethods.IsHead(method) &&
        !HttpMethods.IsOptions(method) &&
        !HttpMethods.IsTrace(method);

    private static RateLimitPartition<string> Window(string partition, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });

    private static Task WriteFailureAsync(HttpContext context, int statusCode, string code)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        return context.Response.WriteAsJsonAsync(
            new { type = "about:blank", title = code, status = statusCode, code },
            cancellationToken: context.RequestAborted);
    }
}
