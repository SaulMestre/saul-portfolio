import { Button } from "../components/ui/button";
import type { ProjectList } from "../features/projects/project-contract";
import { ProjectDetailView, ProjectListView } from "../features/projects/project-presentation";
import { useProjectDetail, type LoadProjectDetail } from "../features/projects/use-project-detail";
import { projectMessages } from "../localization/project-messages";

type ExplorerProps = { list: ProjectList; loadDetails: LoadProjectDetail };

/** Embedded layout only: the MCP host owns the container, the conversation and the session. */
export function ProjectExplorer({ list, loadDetails }: ExplorerProps) {
  const labels = projectMessages[list.locale];
  const { state, open, close } = useProjectDetail(loadDetails, list.locale);

  if (state.status === "ready") {
    return (
      <section className="space-y-4" lang={list.locale} aria-label={labels.heading}>
        <Button variant="outline" onClick={close}>
          {labels.back}
        </Button>
        <ProjectDetailView project={state.project} labels={labels} />
      </section>
    );
  }

  return (
    <section className="space-y-4" lang={list.locale} aria-label={labels.heading}>
      <h2 className="text-xl font-semibold">{labels.heading}</h2>
      {state.status === "loading" && <p role="status">{labels.loading}</p>}
      {state.status === "error" && <p role="alert">{labels.error}</p>}
      <ProjectListView
        projects={list.projects}
        labels={labels}
        onOpen={(id) => void open(id)}
        isBusy={state.status === "loading"}
      />
    </section>
  );
}
