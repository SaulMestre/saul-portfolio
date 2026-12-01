import { Card } from "../../components/ui/card";

export type FeaturedProject = Readonly<{
  id: string;
  title: string;
  description: string;
  href?: string;
}>;

export function ProjectCard({ project }: { project: FeaturedProject }) {
  return (
    <Card>
      <h3 className="text-xl font-semibold">
        {project.href ? (
          <a className="ui-text-link" href={project.href}>
            {project.title}
          </a>
        ) : (
          project.title
        )}
      </h3>
      <p className="mt-2 text-ink-muted">{project.description}</p>
    </Card>
  );
}
