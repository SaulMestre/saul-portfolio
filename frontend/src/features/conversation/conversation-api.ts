import {
  conversationFailureFromProblem,
  conversationRequestSchema,
  conversationStatusSchema,
  conversationStatusV2Schema,
  conversationVersionHeader,
  parseConversationResponse,
  type ConversationFailure,
  type ConversationRequest,
  type ConversationResponse,
  type ConversationVersion,
} from "./conversation-schema";

const basePath = "/api/conversations";
const defaultBusyRetrySeconds = 5;
const maximumRetrySeconds = 3600;
const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export type SendResult =
  | { ok: true; response: ConversationResponse }
  | { ok: false; failure: ConversationFailure | "cancelled"; retryAfterSeconds: number | null };

export type ConversationCapabilities = {
  available: boolean;
  version: ConversationVersion;
  streaming: boolean;
};

const unavailable: ConversationCapabilities = { available: false, version: 1, streaming: false };

function failed(
  failure: ConversationFailure | "cancelled",
  retryAfterSeconds: number | null = null,
): SendResult {
  return { ok: false, failure, retryAfterSeconds };
}

function isAbort(error: unknown, signal: AbortSignal | undefined): boolean {
  return signal?.aborted === true || (error instanceof DOMException && error.name === "AbortError");
}

async function readJson(response: Response): Promise<unknown> {
  try {
    return await response.json();
  } catch (error: unknown) {
    if (!(error instanceof SyntaxError)) throw error;
    return null;
  }
}

function readRetryAfter(response: Response): number | null {
  const value = response.headers.get("Retry-After");
  if (!value || !/^\d{1,4}$/.test(value)) return null;
  const seconds = Number(value);
  return seconds >= 1 && seconds <= maximumRetrySeconds ? seconds : null;
}

/** Uses version 2 only when the server advertises it; an older server answers with version 1. */
export async function getConversationCapabilities(
  signal?: AbortSignal,
): Promise<ConversationCapabilities> {
  try {
    const response = await fetch(`${basePath}/status`, {
      method: "GET",
      headers: { Accept: "application/json", [conversationVersionHeader]: "2" },
      cache: "no-store",
      credentials: "omit",
      signal,
    });
    if (!response.ok) return unavailable;
    const body = await readJson(response);
    const current = conversationStatusV2Schema.safeParse(body);
    if (current.success) {
      const { available, streamingAvailable } = current.data;
      return { available, version: 2, streaming: streamingAvailable };
    }
    const legacy = conversationStatusSchema.safeParse(body);
    return legacy.success ? { ...unavailable, available: legacy.data.available } : unavailable;
  } catch (error: unknown) {
    if (error instanceof TypeError || error instanceof DOMException) return unavailable;
    throw error;
  }
}

export async function sendConversationMessage(
  request: ConversationRequest,
  signal?: AbortSignal,
  version: ConversationVersion = 1,
): Promise<SendResult> {
  const validated = conversationRequestSchema.safeParse(request);
  if (!validated.success) return failed("invalid_request");

  try {
    const response = await fetch(`${basePath}/messages`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
        ...(version === 2 ? { [conversationVersionHeader]: "2" } : {}),
      },
      body: JSON.stringify(validated.data),
      cache: "no-store",
      credentials: "omit",
      signal,
    });
    const body = await readJson(response);
    if (!response.ok) {
      const failure = conversationFailureFromProblem(body) ?? "unavailable";
      const retryAfter = readRetryAfter(response);
      return failed(
        failure,
        failure === "busy" ? (retryAfter ?? defaultBusyRetrySeconds) : retryAfter,
      );
    }
    const answer = parseConversationResponse(body, version);
    return answer?.requestId === request.requestId
      ? { ok: true, response: answer }
      : failed("unavailable");
  } catch (error: unknown) {
    if (isAbort(error, signal)) return failed("cancelled");
    if (error instanceof TypeError || error instanceof DOMException) return failed("unavailable");
    throw error;
  }
}

export async function resetConversation(conversationId: string): Promise<boolean> {
  if (!guidPattern.test(conversationId)) return false;
  try {
    const response = await fetch(`${basePath}/${conversationId}`, {
      method: "DELETE",
      cache: "no-store",
      credentials: "omit",
    });
    return response.status === 204;
  } catch (error: unknown) {
    if (error instanceof TypeError || error instanceof DOMException) return false;
    throw error;
  }
}
