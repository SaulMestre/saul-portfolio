using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Portfolio.Api.Mcp;

[McpServerResourceType]
public sealed class PortfolioMcpResources
{
    public const string ResourceUri = "ui://portfolio/projects.html";
    public const string ResourceMimeType = "text/html;profile=mcp-app";

    [McpServerResource(UriTemplate = ResourceUri, Name = "Portfolio projects", MimeType = ResourceMimeType)]
    [McpMeta("ui", JsonValue = """{"csp":{"connectDomains":[],"resourceDomains":[],"frameDomains":[],"baseUriDomains":[]}}""")]
    [Description("Interactive portfolio project explorer.")]
    public static TextResourceContents ReadProjects()
    {
        using var stream = typeof(PortfolioMcpResources).Assembly.GetManifestResourceStream("Portfolio.Mcp.Projects.html")!;
        using var reader = new StreamReader(stream);
        return new TextResourceContents
        {
            Uri = ResourceUri,
            MimeType = ResourceMimeType,
            Text = reader.ReadToEnd(),
            Meta = new JsonObject
            {
                ["ui"] = JsonNode.Parse("""{"csp":{"connectDomains":[],"resourceDomains":[],"frameDomains":[],"baseUriDomains":[]}}""")
            }
        };
    }
}
