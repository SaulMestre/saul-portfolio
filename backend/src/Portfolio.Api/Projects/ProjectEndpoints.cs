using Microsoft.AspNetCore.Http.Timeouts;
using Portfolio.Application.Projects;
using Portfolio.Domain.Projects;

namespace Portfolio.Api.Projects;

public static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/portfolio/projects");
        group.WithRequestTimeout(TimeSpan.FromSeconds(5));
        group.MapGet("", List);
        group.MapGet("/{id}", Get);
        app.MapGet("/api/portfolio/openapi.json", OpenApi);
    }

    private static IResult OpenApi()
    {
        var stream = typeof(ProjectEndpoints).Assembly.GetManifestResourceStream("Portfolio.Projects.OpenApi.json")
            ?? throw new InvalidOperationException("Public project contract is missing.");
        return Results.File(stream, "application/json");
    }

    private static async Task<IResult> List(
        string? locale,
        ProjectQueries queries,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        if (locale is null || !ProjectRules.IsValidLocale(locale))
        {
            return Results.Problem(statusCode: 400, title: "Invalid locale");
        }

        try
        {
            return Results.Ok(await queries.ListAsync(locale, cancellationToken));
        }
        catch (Exception exception) when (
            exception is Npgsql.NpgsqlException or TimeoutException or InvalidOperationException)
        {
            logger.LogWarning("The public project catalog could not be read.");
            return Results.Problem(statusCode: 503, title: "Project catalog unavailable");
        }
    }

    private static async Task<IResult> Get(
        string id,
        string? locale,
        ProjectQueries queries,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        if (locale is null || !ProjectRules.IsValidLocale(locale) || !ProjectRules.IsValidId(id))
        {
            return Results.Problem(statusCode: 400, title: "Invalid project query");
        }

        try
        {
            var project = await queries.GetAsync(id, locale, cancellationToken);
            return project is null ? Results.NotFound() : Results.Ok(project);
        }
        catch (Exception exception) when (
            exception is Npgsql.NpgsqlException or TimeoutException or InvalidOperationException)
        {
            logger.LogWarning("A public project could not be read.");
            return Results.Problem(statusCode: 503, title: "Project catalog unavailable");
        }
    }
}
