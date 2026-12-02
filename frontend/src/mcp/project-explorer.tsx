import { useState } from "react";
import { Button } from "../components/ui/button";
import { Card } from "../components/ui/card";
import { ProjectCard } from "../features/projects/project-card";
import {
  projectDetailSchema,
  type ProjectDetail,
  type ProjectList,
} from "../features/projects/project-contract";

const copy = {
  en: {
    heading: "Portfolio projects",
    empty: "No published projects.",
    open: "Explore",
    back: "All projects",
    loading: "Loading details…",
    error: "Details unavailable. Try again.",
    technologies: "Technologies",
  },
  es: {
    heading: "Proyectos del portfolio",
    empty: "No hay proyectos publicados.",
    open: "Explorar",
    back: "Todos los proyectos",
    loading: "Cargando detalles…",
    error: "Detalles no disponibles. Inténtalo de nuevo.",
    technologies: "Tecnologías",
  },
};

type Selection =
  | { status: "list" | "loading" | "error" }
  | { status: "detail"; project: ProjectDetail };

type ExplorerProps = {
  list: ProjectList;
  loadDetails: (id: string, locale: ProjectList["locale"]) => Promise<unknown>;
};

export function ProjectExplorer({ list, loadDetails }: ExplorerProps) {
  const labels = copy[list.locale];
  const [selection, setSelection] = useState<Selection>({ status: "list" });

  async function explore(id: string) {
    setSelection({ status: "loading" });
    try {
      const parsed = projectDetailSchema.safeParse(await loadDetails(id, list.locale));
      if (!parsed.success || parsed.data.id !== id) {
        setSelection({ status: "error" });
        return;
      }
      setSelection({ status: "detail", project: parsed.data });
    } catch {
      setSelection({ status: "error" });
    }
  }

  if (selection.status === "detail") {
    const project = selection.project;
    return (
      <section className="space-y-4" lang={list.locale} aria-label={labels.heading}>
        <Button variant="outline" onClick={() => setSelection({ status: "list" })}>
          {labels.back}
        </Button>
        <Card>
          <h2 className="text-xl font-semibold">{project.title}</h2>
          <p className="mt-2 text-ink-muted">{project.summary}</p>
          <p className="mt-4">{project.detail}</p>
          <h3 className="mt-4 font-semibold">{labels.technologies}</h3>
          <ul role="list" className="mt-2 flex flex-wrap gap-2">
            {project.technologies.map((technology, index) => (
              <li className="rounded-md bg-surface-muted px-2 py-1" key={index}>
                {technology}
              </li>
            ))}
          </ul>
        </Card>
      </section>
    );
  }

  return (
    <section className="space-y-4" lang={list.locale} aria-label={labels.heading}>
      <h2 className="text-xl font-semibold">{labels.heading}</h2>
      {selection.status === "loading" && <p role="status">{labels.loading}</p>}
      {selection.status === "error" && <p role="alert">{labels.error}</p>}
      {list.projects.length === 0 ? (
        <p>{labels.empty}</p>
      ) : (
        <ul role="list" className="grid gap-4 sm:grid-cols-2">
          {list.projects.map((project) => (
            <li className="space-y-2" key={project.id}>
              <ProjectCard
                project={{ id: project.id, title: project.title, description: project.summary }}
              />
              <Button
                variant="outline"
                disabled={selection.status === "loading"}
                onClick={() => void explore(project.id)}
                aria-label={`${labels.open}: ${project.title}`}
              >
                {labels.open}
              </Button>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
