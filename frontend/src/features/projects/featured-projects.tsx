import { messages, type Locale } from "../../localization/messages";
import { ProjectCard, type FeaturedProject } from "./project-card";

type FeaturedProjectsProps = {
  locale: Locale;
  projects: readonly FeaturedProject[] | null;
};

export function FeaturedProjects({ locale, projects }: FeaturedProjectsProps) {
  const copy = messages[locale];

  return (
    <section id="projects" aria-labelledby="featured-projects-heading">
      <h2 id="featured-projects-heading" className="text-3xl font-semibold">
        {copy.featuredProjectsHeading}
      </h2>
      {projects === null ? (
        <p className="mt-4 text-ink-muted">{copy.featuredProjectsUnavailable}</p>
      ) : projects.length === 0 ? (
        <p className="mt-4 text-ink-muted">{copy.featuredProjectsEmpty}</p>
      ) : (
        <ul className="mt-6 grid gap-5 sm:grid-cols-2 lg:grid-cols-3" role="list">
          {projects.map((project) => (
            <li key={project.id} className="portfolio-project">
              <div className="portfolio-project-art" aria-hidden="true">
                <span>&lt;/&gt;</span>
              </div>
              <ProjectCard project={project} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
