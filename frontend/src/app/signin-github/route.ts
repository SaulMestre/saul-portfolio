import { proxyAdminRequest } from "../../features/admin/admin-proxy";

export const dynamic = "force-dynamic";

export async function GET(request: Request) {
  return proxyAdminRequest(request, "/signin-github");
}
