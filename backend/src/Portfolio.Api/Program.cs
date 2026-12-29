using Portfolio.Api.Administration;
using Portfolio.Api.Conversations;
using Portfolio.Api.Mcp;
using Portfolio.Api.Projects;
using Portfolio.Api.Security;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Application.Projects;
using Portfolio.Infrastructure.Projects;

var builder = WebApplication.CreateBuilder(args);
var adminOptions = AdminOptions.Bind(builder.Configuration);
var adminAvailability = adminOptions.GetAvailability();
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.AddPublicReadSecurity();
builder.Services.AddSingleton(adminOptions);
builder.Services.AddSingleton(adminAvailability);
builder.AddAdminRequestSecurity(adminOptions);
builder.AddAdminAuthentication(adminOptions, adminAvailability);
builder.Services.AddAdminKnowledgeServices(adminAvailability, adminOptions.AuditRetentionEnabled);
builder.Services.AddConversation(builder.Configuration);
builder.Services.AddSingleton<IProjectCatalog>(ApprovedProjectCatalog.Create());
builder.Services.AddSingleton<ProjectQueries>();
builder.Services.AddSingleton(provider => new PublishedKnowledgeAccess(
    provider.GetRequiredService<ProjectQueries>(),
    provider.GetService<IEvidenceRetriever>(),
    provider.GetService<PublishedKnowledgeQueries>(),
    provider.GetRequiredService<IConversationFailureDiagnostics>()));
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithRequestFilters(filters => filters.AddCallToolFilter(next => (context, cancellationToken) =>
        PortfolioMcpRequestPolicy.ExecuteAsync(context.Params, token => next(context, token),
            PortfolioMcpRequestPolicy.ExecutionBudget, cancellationToken)))
    .WithTools<PortfolioMcpTools>()
    .WithResources<PortfolioMcpResources>();

var app = builder.Build();
if (adminAvailability.ReasonCode == AdminOptions.IncompleteConfigurationReasonCode)
{
    app.Logger.LogWarning(
        "Administration is unavailable because its configuration is incomplete. Reason: {ReasonCode}",
        adminAvailability.ReasonCode);
}

app.UseExceptionHandler();
app.UseRouting();
app.UseAdminProxySecurity(adminOptions, adminAvailability);
app.UseCallbackOriginValidation(adminOptions, adminAvailability);
app.UseAuthentication();
app.UseAdminCookieAuthentication(adminAvailability);
app.UsePublicReadSecurity();
app.UseAdminRequestSecurity(adminOptions, adminAvailability);
app.UseAuthorization();
app.MapHealthChecks("/health");
app.MapProjectEndpoints();
app.MapConversationEndpoints();
app.MapAdminEndpoints(adminOptions);
app.MapMcp("/mcp");
app.Run();

public partial class Program { }
