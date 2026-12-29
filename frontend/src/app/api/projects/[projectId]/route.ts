import { projectIdSchema } from "../../../../features/projects/project-contract";
import { loadPublicProject } from "../../../../features/projects/public-projects";
import { isLocale } from "../../../../localization/messages";

export const dynamic = "force-dynamic";

const headers = { "Cache-Control": "no-store" };

function problem(status: number, code: string): Response {
  return Response.json({ type: code, title: code, status, code }, { status, headers });
}

/** Same-origin access to one published project for interactive detail views. */
export async function GET(
  request: Request,
  { params }: { params: Promise<{ projectId: string }> },
): Promise<Response> {
  const id = projectIdSchema.safeParse((await params).projectId);
  const locale = new URL(request.url).searchParams.get("locale") ?? "";
  if (!id.success || !isLocale(locale)) return problem(400, "project.invalid_request");

  const result = await loadPublicProject(id.data, locale, process.env.PORTFOLIO_API_URL);
  if (result.status === "found") return Response.json(result.project, { headers });
  return result.status === "not_found"
    ? problem(404, "project.not_found")
    : problem(503, "project.unavailable");
}
