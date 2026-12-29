import { useEffect, useRef } from "react";
import { Button } from "../../components/ui/button";
import { projectMessages } from "../../localization/project-messages";
import type { Locale } from "../../localization/messages";
import {
  ProjectDetailView,
  ProjectListView,
  ProjectTechnologiesView,
} from "../projects/project-presentation";
import type { ProjectDetail } from "../projects/project-contract";
import type { ProjectDetailState } from "../projects/use-project-detail";
import type { ConversationPresentation } from "./conversation-schema";

type ConversationPresentationsProps = {
  locale: Locale;
  presentations: readonly ConversationPresentation[];
  onOpen: (id: string, trigger: HTMLElement) => void;
  onShow: (project: ProjectDetail, trigger: HTMLElement) => void;
};

export function ConversationPresentations({
  locale,
  presentations,
  onOpen,
  onShow,
}: ConversationPresentationsProps) {
  const labels = projectMessages[locale];
  return (
    <div className="conversation-presentations">
      {presentations.map((view) => {
        switch (view.kind) {
          case "projectList":
            return (
              <ProjectListView
                key={view.kind}
                projects={view.data.projects}
                labels={labels}
                onOpen={onOpen}
              />
            );
          case "projectDetail":
            return (
              <ProjectListView
                key={view.kind}
                projects={[view.data]}
                labels={labels}
                onOpen={(_id, trigger) => onShow(view.data, trigger)}
              />
            );
          case "technologies":
            return (
              <ProjectTechnologiesView
                key={view.kind}
                projects={view.data.projects}
                labels={labels}
                onOpen={onOpen}
              />
            );
        }
      })}
    </div>
  );
}

type ConversationDetailPanelProps = {
  locale: Locale;
  state: Exclude<ProjectDetailState, { status: "closed" }>;
  openings: number;
  onRetry: (id: string) => void;
  onClose: () => void;
};

/** Beside the conversation on wide screens and in the page flow on narrow ones, so it never covers the composer. */
export function ConversationDetailPanel({
  locale,
  state,
  openings,
  onRetry,
  onClose,
}: ConversationDetailPanelProps) {
  const labels = projectMessages[locale];
  const panelRef = useRef<HTMLElement | null>(null);

  // Every opening and retry is an explicit request, so moving focus to the panel follows the visitor's action.
  useEffect(() => panelRef.current?.focus(), [openings]);

  return (
    <section
      ref={panelRef}
      tabIndex={-1}
      aria-label={labels.detail}
      className="conversation-panel"
      onKeyDown={(event) => {
        if (event.key === "Escape") onClose();
      }}
    >
      <Button variant="outline" size="sm" onClick={onClose}>
        {labels.close}
      </Button>
      {state.status === "loading" && <p role="status">{labels.loading}</p>}
      {state.status === "error" && (
        <>
          <p role="alert">{labels.error}</p>
          <Button variant="secondary" size="sm" onClick={() => onRetry(state.id)}>
            {labels.retry}
          </Button>
        </>
      )}
      {state.status === "ready" && (
        <ProjectDetailView project={state.project} labels={labels} showLink />
      )}
    </section>
  );
}
