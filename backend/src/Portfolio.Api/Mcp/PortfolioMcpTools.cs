using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Portfolio.Application.Projects;
using Portfolio.Domain.Projects;

namespace Portfolio.Api.Mcp;

[McpServerToolType]
public sealed class PortfolioMcpTools(ProjectQueries queries)
{
    [McpServerTool(Name = "list_projects", Title = "List portfolio projects",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(ProjectListResult))]
    [McpMeta("ui", JsonValue = """{"resourceUri":"ui://portfolio/projects.html"}""")]
    [Description("List approved public software projects in English or Spanish. Use this to discover project identifiers before requesting details.")]
    public CallToolResult List(
        [Description("Language code: en for English or es for Spanish."), Required, StringLength(2)] string locale,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ProjectRules.IsValidLocale(locale))
        {
            return Error("Invalid locale. Choose en or es.");
        }

        return Success(queries.List(locale));
    }

    [McpServerTool(Name = "get_project_details", Title = "Get portfolio project details",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(PublicProjectDetail))]
    [Description("Read approved project details and technologies by identifier. Only published portfolio projects are available.")]
    public CallToolResult Get(
        [Description("Language code: en for English or es for Spanish."), Required, StringLength(2)] string locale,
        [Description("Project identifier returned by list_projects."), Required, StringLength(64)] string project_id,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ProjectRules.IsValidLocale(locale) || !ProjectRules.IsValidId(project_id))
        {
            return Error("Invalid project query.");
        }

        var project = queries.Get(project_id, locale);
        return project is null ? Error("Project not found.") : Success(project);
    }

    private static CallToolResult Success<T>(T result)
    {
        var structured = JsonSerializer.SerializeToElement(result, JsonSerializerOptions.Web);
        return new CallToolResult
        {
            StructuredContent = structured,
            Content = [new TextContentBlock { Text = structured.GetRawText() }]
        };
    }

    private static CallToolResult Error(string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = message }]
    };
}
