import { proxyReset } from "../conversation-proxy";

export const dynamic = "force-dynamic";

type RouteContext = { params: Promise<{ conversationId: string }> };

export async function DELETE(request: Request, context: RouteContext) {
  const { conversationId } = await context.params;
  return proxyReset(request, conversationId);
}
