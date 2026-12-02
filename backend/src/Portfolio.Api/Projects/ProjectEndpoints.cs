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

    private static IResult List(string? locale, ProjectQueries queries)
    {
        if (locale is null || !ProjectRules.IsValidLocale(locale))
        {
            return Results.Problem(statusCode: 400, title: "Invalid locale");
        }

        return Results.Ok(queries.List(locale));
    }

    private static IResult Get(string id, string? locale, ProjectQueries queries)
    {
        if (locale is null || !ProjectRules.IsValidLocale(locale) || !ProjectRules.IsValidId(id))
        {
            return Results.Problem(statusCode: 400, title: "Invalid project query");
        }

        var project = queries.Get(id, locale);
        return project is null ? Results.NotFound() : Results.Ok(project);
    }
}
