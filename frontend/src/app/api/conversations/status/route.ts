import { proxyStatus } from "../conversation-proxy";

export const dynamic = "force-dynamic";

export function GET(request: Request) {
  return proxyStatus(request);
}
