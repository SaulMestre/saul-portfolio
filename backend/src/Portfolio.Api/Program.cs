using Portfolio.Api.Projects;
using Portfolio.Application.Projects;
using Portfolio.Infrastructure.Projects;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IProjectCatalog>(ApprovedProjectCatalog.Create());
builder.Services.AddSingleton<ProjectQueries>();

var app = builder.Build();
app.UseExceptionHandler();
app.MapHealthChecks("/health");
app.MapProjectEndpoints();
app.Run();

public partial class Program { }
