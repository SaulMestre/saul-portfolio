using System.Text.Json;
using Portfolio.Application.Ai;

namespace Portfolio.Infrastructure.Ai.Gemini;

public sealed class GeminiLanguageModelProvider(GeminiTransport transport, LanguageModelOptions options)
    : ILanguageModelProvider
{
    private const int MaximumProposals = 2;

    public async Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new
        {
            locale = request.Locale,
            history = request.Turns,
            question = request.Question,
            focus = request.Focus,
            discussed = request.Discussed,
            projects = request.Projects,
            evidence = request.Evidence
        });
        var schema = AnswerSchema(offersPresentations: request.Projects.Count > 0);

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
                    GeminiTransport.Usage(root, "candidatesTokenCount")), ReadPresentations(item));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            return LanguageModelResult.Failed(AiProviderFailureKind.InvalidResponse);
        }
    }

    private static object AnswerSchema(bool offersPresentations)
    {
        var properties = new Dictionary<string, object>
        {
            ["outcome"] = new { type = "string", @enum = new[] { "supported", "insufficient_knowledge", "out_of_scope" } },
            ["answer"] = new { type = "string" },
            ["sourceIds"] = new { type = "array", items = new { type = "string" } }
        };
        if (offersPresentations)
        {
            properties["presentations"] = new
            {
                type = "array",
                maxItems = MaximumProposals,
                items = new
                {
                    type = "object",
                    properties = new
                    {
                        kind = new { type = "string", @enum = new[] { "projectList", "projectDetail", "technologies" } },
                        projectIds = new { type = "array", items = new { type = "string" } }
                    },
                    required = new[] { "kind", "projectIds" }
                }
            };
        }

        return new { type = "object", properties, required = new[] { "outcome", "answer", "sourceIds" } };
    }

    // Proposals are optional: a malformed one is ignored instead of invalidating a well-formed answer.
    private static LanguageModelPresentation[] ReadPresentations(JsonElement answer)
    {
        if (!answer.TryGetProperty("presentations", out var proposals) || proposals.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [.. proposals.EnumerateArray().Take(MaximumProposals)
            .Where(item => item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String &&
                item.TryGetProperty("projectIds", out var ids) && ids.ValueKind == JsonValueKind.Array &&
                ids.EnumerateArray().All(id => id.ValueKind == JsonValueKind.String))
            .Select(item => new LanguageModelPresentation(item.GetProperty("kind").GetString()!,
                item.GetProperty("projectIds").EnumerateArray().Select(id => id.GetString()!).ToArray()))];
    }
}
