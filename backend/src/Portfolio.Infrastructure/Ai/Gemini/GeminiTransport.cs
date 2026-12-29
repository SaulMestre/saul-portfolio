using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Portfolio.Application.Ai;

namespace Portfolio.Infrastructure.Ai.Gemini;

public sealed class GeminiTransport(HttpClient client, string credential) : IDisposable
{
    private const int MaximumRetryAfterSeconds = 300;

    public async Task<JsonDocument> PostAsync(string model, string operation, object body,
        int timeoutSeconds, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(credential) || string.IsNullOrWhiteSpace(model) ||
            model.StartsWith('.') || model.EndsWith('.') || model.Contains("..", StringComparison.Ordinal) ||
            !model.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.'))
        {
            throw new AiProviderException(AiProviderFailureKind.Misconfigured);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{model}:{operation}");
        request.Headers.Add("x-goog-api-key", credential);
        request.Content = JsonContent.Create(body);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            using var response = await client.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new AiProviderException(Classify(response));
            }

            return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(timeout.Token),
                cancellationToken: timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiProviderException(AiProviderFailureKind.Timeout);
        }
        catch (JsonException)
        {
            throw new AiProviderException(AiProviderFailureKind.InvalidResponse);
        }
    }

    // Only the numeric status and a bounded wait leave this method; the response body is never read.
    private static AiProviderFailure Classify(HttpResponseMessage response)
    {
        var kind = response.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => AiProviderFailureKind.RateLimited,
            // An unknown model is reported as not found.
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound =>
                AiProviderFailureKind.Misconfigured,
            HttpStatusCode.BadRequest => AiProviderFailureKind.InvalidRequest,
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => AiProviderFailureKind.Timeout,
            _ => AiProviderFailureKind.Unavailable
        };
        var wait = kind is AiProviderFailureKind.RateLimited or AiProviderFailureKind.Unavailable
            ? response.Headers.RetryAfter?.Delta
            : null;
        return new AiProviderFailure(kind, (int)response.StatusCode,
            wait is { } delay ? (int)Math.Clamp(delay.TotalSeconds, 1, MaximumRetryAfterSeconds) : null);
    }

    public void Dispose() => client.Dispose();

    public static object Content(string text) => new { parts = new[] { new { text } } };

    public static int Usage(JsonElement root, string name) =>
        root.TryGetProperty("usageMetadata", out var usage) && usage.TryGetProperty(name, out var value) &&
        value.TryGetInt32(out var count) && count >= 0 ? count : 0;
}
