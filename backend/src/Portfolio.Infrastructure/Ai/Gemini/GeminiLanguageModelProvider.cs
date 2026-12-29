using System.Text.Json;
using Portfolio.Application.Ai;

namespace Portfolio.Infrastructure.Ai.Gemini;

public sealed class GeminiLanguageModelProvider(GeminiTransport transport, LanguageModelOptions options)
    : ILanguageModelProvider
{
    public async Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new
        {
            locale = request.Locale,
            history = request.Turns,
            question = request.Question,
            focus = request.Focus,
            discussed = request.Discussed,
            evidence = request.Evidence
        });
        var schema = new
        {
            type = "object",
            properties = new
            {
                outcome = new { type = "string", @enum = new[] { "supported", "insufficient_knowledge", "out_of_scope" } },
                answer = new { type = "string" },
                sourceIds = new { type = "array", items = new { type = "string" } }
            },
            required = new[] { "outcome", "answer", "sourceIds" }
        };

        using var result = await transport.PostAsync(options.Model, "generateContent", new
        {
            systemInstruction = GeminiTransport.Content(request.Instructions),
            contents = new[] { GeminiTransport.Content(payload) },
            generationConfig = new { maxOutputTokens = 2048, responseMimeType = "application/json", responseJsonSchema = schema }
        }, options.TimeoutSeconds, cancellationToken);

        try
        {
            var root = result.RootElement;
            var candidate = root.GetProperty("candidates")[0];
            if (candidate.GetProperty("finishReason").GetString() != "STOP")
            {
                return LanguageModelResult.Failed(AiProviderFailureKind.InvalidResponse);
            }

            var text = string.Concat(candidate.GetProperty("content").GetProperty("parts").EnumerateArray()
                .Where(part => part.TryGetProperty("text", out _) &&
                    (!part.TryGetProperty("thought", out var thought) || thought.ValueKind != JsonValueKind.True))
                .Select(part => part.GetProperty("text").GetString()));
            using var answer = JsonDocument.Parse(text);
            var item = answer.RootElement;
            var kind = item.GetProperty("outcome").GetString() switch
            {
                "supported" => AssistantAnswerKind.Supported,
                "insufficient_knowledge" => AssistantAnswerKind.InsufficientKnowledge,
                "out_of_scope" => AssistantAnswerKind.OutOfScope,
                _ => throw new JsonException()
            };
            var sources = item.GetProperty("sourceIds").EnumerateArray().Select(id => id.GetGuid()).ToArray();
            return LanguageModelResult.Success(kind, item.GetProperty("answer").GetString() ?? "", sources,
                new AiUsage(GeminiTransport.Usage(root, "promptTokenCount"),
                    GeminiTransport.Usage(root, "candidatesTokenCount")));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            return LanguageModelResult.Failed(AiProviderFailureKind.InvalidResponse);
        }
    }
}
