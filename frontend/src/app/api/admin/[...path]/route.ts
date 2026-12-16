import { proxyAdminRequest } from "../../../../features/admin/admin-proxy";

export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ path: string[] }> };

export async function GET(request: Request, context: RouteContext) {
  return forward(request, context);
}

export async function POST(request: Request, context: RouteContext) {
  return forward(request, context);
}

async function forward(request: Request, context: RouteContext) {
  const { path } = await context.params;
  return proxyAdminRequest(request, `/api/admin/${path.join("/")}`);
}
