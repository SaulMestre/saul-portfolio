using Portfolio.Api.Mcp;
using Portfolio.Api.Projects;
using Portfolio.Api.Security;
using Portfolio.Application.Projects;
using Portfolio.Infrastructure.Projects;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.AddPublicReadSecurity();
builder.Services.AddSingleton<IProjectCatalog>(ApprovedProjectCatalog.Create());
builder.Services.AddSingleton<ProjectQueries>();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithRequestFilters(filters => filters.AddCallToolFilter(next => (context, cancellationToken) =>
        PortfolioMcpRequestPolicy.ExecuteAsync(context.Params, token => next(context, token),
            PortfolioMcpRequestPolicy.ExecutionBudget, cancellationToken)))
    .WithTools<PortfolioMcpTools>()
    .WithResources<PortfolioMcpResources>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseRouting();
app.UsePublicReadSecurity();
app.MapHealthChecks("/health");
app.MapProjectEndpoints();
app.MapMcp("/mcp");
app.Run();

public partial class Program { }
