using System.Text.Json;
using ModelContextProtocol.Protocol;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Projects;

namespace Portfolio.Api.Mcp;

public static class PortfolioMcpRequestPolicy
{
    public static readonly TimeSpan ExecutionBudget = TimeSpan.FromSeconds(5);

    public static async ValueTask<CallToolResult> ExecuteAsync(
        CallToolRequestParams request,
        Func<CancellationToken, ValueTask<CallToolResult>> execute,
        TimeSpan budget,
        CancellationToken cancellationToken)
    {
        if (!HasValidArguments(request))
        {
            return Error("Invalid tool arguments.");
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(budget);
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            var result = await execute(deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested &&
            !cancellationToken.IsCancellationRequested)
        {
            return Error("Portfolio query timed out.");
        }
    }

    private static bool HasValidArguments(CallToolRequestParams request)
    {
        var arguments = request.Arguments;
        return request.Name switch
        {
            "list_projects" => arguments is { Count: 1 } && IsLocale(arguments),
            "get_project_details" => arguments is { Count: 2 } && IsLocale(arguments) &&
                arguments.TryGetValue("project_id", out var id) &&
                id.ValueKind == JsonValueKind.String && ProjectRules.IsValidId(id.GetString()),
            "search_knowledge" => arguments is { Count: 2 or 3 } && IsLocale(arguments) && IsQuery(arguments) &&
                (arguments.Count == 2 || HasSubjects(arguments)),
            "fetch_knowledge" => arguments is { Count: 2 } && IsLocale(arguments) &&
                arguments.TryGetValue("passageId", out var passage) && passage.ValueKind == JsonValueKind.String &&
                Guid.TryParseExact(passage.GetString(), "D", out var passageId) && passageId != Guid.Empty,
            _ => true // Preserve the SDK's unknown-tool protocol error.
        };
    }

    private static bool IsQuery(IDictionary<string, JsonElement> arguments) =>
        arguments.TryGetValue("query", out var query) && query.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(query.GetString()) &&
        query.GetString()!.Length <= PublishedKnowledgeLimits.MaximumQueryLength;

    private static bool HasSubjects(IDictionary<string, JsonElement> arguments) =>
        arguments.TryGetValue("subjectIds", out var subjects) && subjects.ValueKind == JsonValueKind.Array &&
        subjects.GetArrayLength() <= ContextualQuery.MaximumSubjects &&
        subjects.EnumerateArray().All(id =>
            id.ValueKind == JsonValueKind.String && ProjectRules.IsValidId(id.GetString()));

    private static bool IsLocale(IDictionary<string, JsonElement> arguments) =>
        arguments.TryGetValue("locale", out var locale) && locale.ValueKind == JsonValueKind.String &&
        ProjectRules.IsValidLocale(locale.GetString());

    private static CallToolResult Error(string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = message }]
    };
}
