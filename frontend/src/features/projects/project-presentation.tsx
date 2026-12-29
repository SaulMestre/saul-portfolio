import { Button } from "../../components/ui/button";
import { Card } from "../../components/ui/card";
import type { ProjectMessages } from "../../localization/project-messages";
import { ProjectCard } from "./project-card";
import type { ProjectDetail, ProjectSummary, ProjectTechnologies } from "./project-contract";

type OpenProject = (id: string, trigger: HTMLElement) => void;

type ProjectListViewProps = {
  projects: readonly ProjectSummary[];
  labels: ProjectMessages;
  onOpen: OpenProject;
  isBusy?: boolean;
};

export function ProjectListView({ projects, labels, onOpen, isBusy }: ProjectListViewProps) {
  if (projects.length === 0) return <p>{labels.empty}</p>;
  return (
    <ul role="list" className="grid gap-4 sm:grid-cols-2">
      {projects.map((project) => (
        <li className="space-y-2" key={project.id}>
          <ProjectCard
            project={{ id: project.id, title: project.title, description: project.summary }}
          />
          <OpenButton project={project} labels={labels} onOpen={onOpen} isBusy={isBusy} />
        </li>
      ))}
    </ul>
  );
}

type ProjectDetailViewProps = {
  project: ProjectDetail;
  labels: ProjectMessages;
  showLink?: boolean;
};

export function ProjectDetailView({ project, labels, showLink = false }: ProjectDetailViewProps) {
  return (
    <Card>
      <h2 className="text-xl font-semibold">{project.title}</h2>
      <p className="mt-2 text-ink-muted">{project.summary}</p>
      <p className="mt-4">{project.detail}</p>
      <h3 className="mt-4 font-semibold">{labels.technologies}</h3>
      <TechnologyList technologies={project.technologies} />
      {showLink && project.href && (
        <p className="mt-4">
          <a className="ui-text-link" href={project.href} rel="noopener noreferrer">
            {labels.visit}
          </a>
        </p>
      )}
    </Card>
  );
}

type ProjectTechnologiesViewProps = {
  projects: readonly ProjectTechnologies[];
  labels: ProjectMessages;
  onOpen: OpenProject;
};

export function ProjectTechnologiesView({
  projects,
  labels,
  onOpen,
}: ProjectTechnologiesViewProps) {
  return (
    <ul role="list" aria-label={labels.technologies} className="grid gap-4">
      {projects.map((project) => (
        <li key={project.projectId}>
          <Card>
            <h3 className="font-semibold">{project.title}</h3>
            <TechnologyList technologies={project.technologies} />
          </Card>
          <div className="mt-2">
            <OpenButton
              project={{ id: project.projectId, title: project.title }}
              labels={labels}
              onOpen={onOpen}
            />
          </div>
        </li>
      ))}
    </ul>
  );
}

function OpenButton({
  project,
  labels,
  onOpen,
  isBusy = false,
}: {
  project: Pick<ProjectSummary, "id" | "title">;
  labels: ProjectMessages;
  onOpen: OpenProject;
  isBusy?: boolean;
}) {
  return (
    <Button
      variant="outline"
      disabled={isBusy}
      onClick={(event) => onOpen(project.id, event.currentTarget)}
      aria-label={`${labels.open}: ${project.title}`}
    >
      {labels.open}
    </Button>
  );
}

function TechnologyList({ technologies }: { technologies: readonly string[] }) {
  return (
    <ul role="list" className="mt-2 flex flex-wrap gap-2">
      {technologies.map((technology, index) => (
        <li className="rounded-md bg-surface-muted px-2 py-1" key={index}>
          {technology}
        </li>
      ))}
    </ul>
  );
}
