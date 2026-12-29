import { useRef, useState } from "react";
import { projectDetailSchema, type ProjectDetail, type ProjectList } from "./project-contract";

export type LoadProjectDetail = (id: string, locale: ProjectList["locale"]) => Promise<unknown>;

export type ProjectDetailState =
  | { status: "closed" }
  | { status: "loading" | "error"; id: string }
  | { status: "ready"; project: ProjectDetail };

/**
 * Loads one published project at a time through the host's own capability and validates the result.
 * `openings` changes on every explicit request so that a host can move focus to the result.
 */
export function useProjectDetail(load: LoadProjectDetail, locale: ProjectList["locale"]) {
  const [state, setState] = useState<ProjectDetailState>({ status: "closed" });
  const [openings, setOpenings] = useState(0);
  const latestRequest = useRef(0);

  async function open(id: string) {
    const request = ++latestRequest.current;
    setOpenings((count) => count + 1);
    setState({ status: "loading", id });
    let next: ProjectDetailState = { status: "error", id };
    try {
      const parsed = projectDetailSchema.safeParse(await load(id, locale));
      if (parsed.success && parsed.data.id === id) next = { status: "ready", project: parsed.data };
    } catch {
      // The error state is the recoverable result of any transport failure.
    }
    if (request === latestRequest.current) setState(next);
  }

  function show(project: ProjectDetail) {
    latestRequest.current++;
    setOpenings((count) => count + 1);
    setState({ status: "ready", project });
  }

  function close() {
    latestRequest.current++;
    setState({ status: "closed" });
  }

  return { state, openings, open, show, close };
}
