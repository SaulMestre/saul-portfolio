import {
  conversationFailureDetails,
  conversationFailureFromProblem,
  conversationRequestSchema,
  conversationStatusSchema,
  conversationStatusV2Schema,
  conversationVersionHeader,
  parseConversationResponse,
  type ConversationFailure,
  type ConversationFailureDetails,
  type ConversationRequest,
  type ConversationResponse,
  type ConversationStage,
  type ConversationVersion,
} from "./conversation-schema";
import { conversationStreamType, readConversationStream } from "./conversation-stream";

const basePath = "/api/conversations";
const defaultBusyRetrySeconds = 5;
const maximumRetrySeconds = 3600;
const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Failures as the visitor should understand them, including those only version 2 can distinguish. */
export type VisibleFailure =
  | ConversationFailure
  | "configuration"
  | "interrupted"
  | "provider_limited";

export type SendResult =
  | { ok: true; response: ConversationResponse }
  | { ok: false; failure: VisibleFailure | "cancelled"; retryAfterSeconds: number | null };

type SendOptions = {
  version?: ConversationVersion;
  /** Requests the event stream; the server must have advertised it. */
  onStage?: (stage: ConversationStage) => void;
};

export type ConversationCapabilities = {
  available: boolean;
  version: ConversationVersion;
  streaming: boolean;
};

const unavailable: ConversationCapabilities = { available: false, version: 1, streaming: false };

function failed(
  failure: VisibleFailure | "cancelled",
  retryAfterSeconds: number | null = null,
): SendResult {
  return { ok: false, failure, retryAfterSeconds };
}

// Quota is claimed only when the server reports a rate limit, never for a generic outage.
function describe(
  failure: ConversationFailure,
  { failureCategory }: ConversationFailureDetails,
): VisibleFailure {
  if (failure === "busy" && failureCategory === "rateLimited") return "provider_limited";
  if (failure === "unavailable" && failureCategory === "timeout") return "timeout";
  const isPermanent = failureCategory === "configuration" || failureCategory === "invalidRequest";
  return failure === "unavailable" && isPermanent ? "configuration" : failure;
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
  { version = 1, onStage }: SendOptions = {},
): Promise<SendResult> {
  const validated = conversationRequestSchema.safeParse(request);
  if (!validated.success) return failed("invalid_request");

  try {
    const response = await fetch(`${basePath}/messages`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: onStage && version === 2 ? conversationStreamType : "application/json",
        ...(version === 2 ? { [conversationVersionHeader]: "2" } : {}),
      },
      body: JSON.stringify(validated.data),
      cache: "no-store",
      credentials: "omit",
      signal,
    });
    if (onStage && response.ok && response.body && isStream(response)) {
      return await receiveStream(response.body, request.requestId, onStage, signal);
    }
    const body = await readJson(response);
    if (!response.ok) {
      const failure = conversationFailureFromProblem(body) ?? "unavailable";
      const details = version === 2 ? conversationFailureDetails(body) : {};
      const retryAfter = details.retryAfterSeconds ?? readRetryAfter(response);
      return failed(
        describe(failure, details),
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

function isStream(response: Response): boolean {
  return response.headers.get("Content-Type")?.startsWith(conversationStreamType) === true;
}

async function receiveStream(
  body: ReadableStream<Uint8Array>,
  requestId: string,
  onStage: (stage: ConversationStage) => void,
  signal: AbortSignal | undefined,
): Promise<SendResult> {
  try {
    for await (const frame of readConversationStream(body)) {
      if (frame.event === "progress") {
        onStage(frame.stage);
      } else if (frame.event === "failure") {
        const { failure, details } = frame;
        return failed(describe(failure, details), details.retryAfterSeconds ?? null);
      } else {
        return frame.response.requestId === requestId
          ? { ok: true, response: frame.response }
          : failed("unavailable");
      }
    }
  } catch (error: unknown) {
    if (isAbort(error, signal)) return failed("cancelled");
    if (!(error instanceof TypeError || error instanceof DOMException)) throw error;
  }
  return failed("interrupted");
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
