import {
  conversationFailureFromProblem,
  conversationRequestSchema,
  conversationResponseSchema,
  conversationStatusSchema,
  type ConversationFailure,
  type ConversationRequest,
  type ConversationResponse,
} from "./conversation-schema";

const basePath = "/api/conversations";
const defaultBusyRetrySeconds = 5;
const maximumRetrySeconds = 3600;
const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export type SendResult =
  | { ok: true; response: ConversationResponse }
  | { ok: false; failure: ConversationFailure | "cancelled"; retryAfterSeconds: number | null };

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

export async function getConversationStatus(signal?: AbortSignal): Promise<boolean> {
  try {
    const response = await fetch(`${basePath}/status`, {
      method: "GET",
      headers: { Accept: "application/json" },
      cache: "no-store",
      credentials: "omit",
      signal,
    });
    if (!response.ok) return false;
    const parsed = conversationStatusSchema.safeParse(await readJson(response));
    return parsed.success && parsed.data.available;
  } catch (error: unknown) {
    if (error instanceof TypeError || error instanceof DOMException) return false;
    throw error;
  }
}

export async function sendConversationMessage(
  request: ConversationRequest,
  signal?: AbortSignal,
): Promise<SendResult> {
  const validated = conversationRequestSchema.safeParse(request);
  if (!validated.success) return failed("invalid_request");

  try {
    const response = await fetch(`${basePath}/messages`, {
      method: "POST",
      headers: { "Content-Type": "application/json", Accept: "application/json" },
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
    const parsed = conversationResponseSchema.safeParse(body);
    if (!parsed.success || parsed.data.requestId !== request.requestId) {
      return failed("unavailable");
    }
    return { ok: true, response: parsed.data };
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
