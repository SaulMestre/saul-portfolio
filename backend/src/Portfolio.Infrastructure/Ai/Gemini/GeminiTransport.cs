using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Portfolio.Application.Ai;

namespace Portfolio.Infrastructure.Ai.Gemini;

public sealed class GeminiTransport(HttpClient client, string credential) : IDisposable
{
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
                throw new AiProviderException(response.StatusCode switch
                {
                    HttpStatusCode.TooManyRequests => AiProviderFailureKind.RateLimited,
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => AiProviderFailureKind.Misconfigured,
                    HttpStatusCode.BadRequest => AiProviderFailureKind.InvalidRequest,
                    _ => AiProviderFailureKind.Unavailable
                });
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

    public void Dispose() => client.Dispose();

    public static object Content(string text) => new { parts = new[] { new { text } } };

    public static int Usage(JsonElement root, string name) =>
        root.TryGetProperty("usageMetadata", out var usage) && usage.TryGetProperty(name, out var value) &&
        value.TryGetInt32(out var count) && count >= 0 ? count : 0;
}
