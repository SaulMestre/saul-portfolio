import type {
  ConversationFailure,
  ConversationFailureDetails,
} from "../../../features/conversation/conversation-schema";

export type ProxyFailure = ConversationFailure | "forbidden";

const problemStatus: Record<ProxyFailure, number> = {
  invalid_request: 400,
  message_too_large: 413,
  session_expired: 404,
  request_in_progress: 409,
  rate_limited: 429,
  busy: 503,
  unavailable: 503,
  timeout: 504,
  forbidden: 403,
};

export function problemBody(failure: ProxyFailure, details: ConversationFailureDetails = {}) {
  const code = `conversation.${failure}`;
  return { type: code, title: code, status: problemStatus[failure], code, ...details };
}

export function problem(
  failure: ProxyFailure,
  retryAfter: string | null = null,
  details: ConversationFailureDetails = {},
): Response {
  const body = problemBody(failure, details);
  const headers = new Headers({ "Content-Type": "application/json", "Cache-Control": "no-store" });
  if (retryAfter) headers.set("Retry-After", retryAfter);
  return new Response(JSON.stringify(body), { status: body.status, headers });
}
