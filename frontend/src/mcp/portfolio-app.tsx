import { useApp, useHostStyleVariables } from "@modelcontextprotocol/ext-apps/react";
import { useState } from "react";
import { projectListSchema, type ProjectList } from "../features/projects/project-contract";
import { ProjectExplorer } from "./project-explorer";

type View =
  | { status: "waiting" | "error" }
  | { status: "ready"; list: ProjectList; revision: number };

export function PortfolioApp() {
  const [view, setView] = useState<View>({ status: "waiting" });
  const { app, isConnected, error } = useApp({
    appInfo: { name: "Professional portfolio", version: "0.1.0" },
    capabilities: {},
    onAppCreated: (instance) => {
      instance.ontoolresult = (result) => {
        const parsed = projectListSchema.safeParse(result.structuredContent);
        if (result.isError || !parsed.success) {
          setView({ status: "error" });
          return;
        }
        setView((previous) => ({
          status: "ready",
          list: parsed.data,
          revision: previous.status === "ready" ? previous.revision + 1 : 0,
        }));
      };
      instance.ontoolcancelled = () => setView({ status: "error" });
    },
  });
  useHostStyleVariables(app, app?.getHostContext());

  if (error || view.status === "error") return <p role="alert">Portfolio unavailable.</p>;
  if (!app || !isConnected || view.status !== "ready")
    return <p role="status">Loading portfolio…</p>;

  return (
    <ProjectExplorer
      key={view.revision}
      list={view.list}
      loadDetails={async (id, locale) => {
        const result = await app.callServerTool({
          name: "get_project_details",
          arguments: { project_id: id, locale },
        });
        if (result.isError) throw new Error("Project details unavailable.");
        return result.structuredContent;
      }}
    />
  );
}
