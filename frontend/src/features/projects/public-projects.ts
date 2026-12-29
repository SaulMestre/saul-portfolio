import type { Locale } from "../../localization/messages";
import type { FeaturedProject } from "./project-card";
import { projectDetailSchema, projectListSchema, type ProjectDetail } from "./project-contract";

const projectsPath = "/api/portfolio/projects";

function createProjectsUrl(path: string, locale: Locale, baseUrl: string | undefined): URL | null {
  if (!baseUrl || !URL.canParse(baseUrl)) return null;
  const origin = new URL(baseUrl);
  if (!["http:", "https:"].includes(origin.protocol) || origin.username || origin.password) {
    return null;
  }
  const url = new URL(path, origin);
  url.searchParams.set("locale", locale);
  return url;
}

function read(url: URL): Promise<Response> {
  return fetch(url, { cache: "no-store", redirect: "error", signal: AbortSignal.timeout(2000) });
}

export async function loadPublicProjects(
  locale: Locale,
  baseUrl: string | undefined,
): Promise<readonly FeaturedProject[] | null> {
  const url = createProjectsUrl(projectsPath, locale, baseUrl);
  if (!url) return null;

  try {
    const response = await read(url);
    if (!response.ok) return null;
    const parsed = projectListSchema.safeParse(await response.json());
    if (!parsed.success || parsed.data.locale !== locale) return null;
    return parsed.data.projects.map(({ id, title, summary, href }) => ({
      id,
      title,
      description: summary,
      href: href ?? undefined,
    }));
  } catch {
    return null;
  }
}

export type PublicProjectResult =
  | { status: "found"; project: ProjectDetail }
  | { status: "not_found" | "unavailable" };

/** Reads the current publication on every call; the identifier must already be validated. */
export async function loadPublicProject(
  id: string,
  locale: Locale,
  baseUrl: string | undefined,
): Promise<PublicProjectResult> {
  const url = createProjectsUrl(`${projectsPath}/${id}`, locale, baseUrl);
  if (!url) return { status: "unavailable" };

  try {
    const response = await read(url);
    if (response.status === 404) return { status: "not_found" };
    if (!response.ok) return { status: "unavailable" };
    const parsed = projectDetailSchema.safeParse(await response.json());
    return parsed.success && parsed.data.id === id
      ? { status: "found", project: parsed.data }
      : { status: "unavailable" };
  } catch {
    return { status: "unavailable" };
  }
}
