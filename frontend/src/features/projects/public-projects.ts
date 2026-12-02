import type { Locale } from "../../localization/messages";
import type { FeaturedProject } from "./project-card";
import { projectListSchema } from "./project-contract";

export async function loadPublicProjects(
  locale: Locale,
  baseUrl: string | undefined,
): Promise<readonly FeaturedProject[] | null> {
  if (!baseUrl) return null;

  try {
    const origin = new URL(baseUrl);
    if (!["http:", "https:"].includes(origin.protocol) || origin.username || origin.password) {
      return null;
    }
    const url = new URL("/api/portfolio/projects", origin);
    url.searchParams.set("locale", locale);
    const response = await fetch(url, {
      cache: "no-store",
      redirect: "error",
      signal: AbortSignal.timeout(2000),
    });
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
