using Portfolio.Domain.Projects;

namespace Portfolio.Infrastructure.Projects;

public static class ApprovedProjectCatalog
{
    public static ProjectCatalog Create() => new(
    [
        new ProjectRecord(
            "professional-portfolio",
            true,
            new LocalizedProject(
                "Professional portfolio",
                "A software engineering portfolio built with React, TypeScript and ASP.NET Core.",
                "The current implementation includes a bilingual web foundation, theme preferences, a shared visual system and automated quality checks."),
            new LocalizedProject(
                "Portfolio profesional",
                "Un portfolio de ingeniería de software desarrollado con React, TypeScript y ASP.NET Core.",
                "La implementación actual incluye una base web bilingüe, preferencias de tema, un sistema visual compartido y controles de calidad automatizados."),
            ["React", "TypeScript", "Next.js", "ASP.NET Core"])
    ]);
}
