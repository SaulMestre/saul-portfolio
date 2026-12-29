import type { LoadProjectDetail } from "../projects/use-project-detail";

/** Reads through the same-origin route, which checks the current publication on every request. */
export const loadProjectDetail: LoadProjectDetail = async (id, locale) => {
  const response = await fetch(`/api/projects/${encodeURIComponent(id)}?locale=${locale}`, {
    headers: { Accept: "application/json" },
    cache: "no-store",
    credentials: "omit",
  });
  if (!response.ok) throw new Error("Project details unavailable.");
  return response.json();
};
