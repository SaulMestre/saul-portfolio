using Portfolio.Api.Mcp;
using Portfolio.Api.Projects;
using Portfolio.Application.Projects;
using Portfolio.Infrastructure.Projects;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IProjectCatalog>(ApprovedProjectCatalog.Create());
builder.Services.AddSingleton<ProjectQueries>();
builder.Services.AddMcpServer().WithHttpTransport().WithTools<PortfolioMcpTools>();

var app = builder.Build();
app.UseExceptionHandler();
app.MapHealthChecks("/health");
app.MapProjectEndpoints();
app.MapMcp("/mcp");
app.Run();

public partial class Program { }
