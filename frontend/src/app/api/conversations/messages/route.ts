import { proxyMessage } from "../conversation-proxy";

export const dynamic = "force-dynamic";

export function POST(request: Request) {
  return proxyMessage(request);
}
