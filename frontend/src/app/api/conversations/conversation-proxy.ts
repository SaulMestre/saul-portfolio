import { isIP } from "node:net";
import {
  conversationFailureDetails,
  conversationFailureFromProblem,
  conversationStatusSchema,
  conversationStatusV2Schema,
  conversationVersionHeader,
  parseConversationResponse,
  type ConversationVersion,
} from "../../../features/conversation/conversation-schema";
import { conversationStreamType } from "../../../features/conversation/conversation-stream";
import { problem } from "./conversation-problem";
import { isTimeout, relayStream } from "./conversation-stream-relay";

const maximumRequestBytes = 8 * 1024;
const maximumResponseCharacters = 64 * 1024;
const upstreamTimeoutMilliseconds = 25_000;
const defaultBusyRetrySeconds = 5;
const maximumRetrySeconds = 3600;
const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const headerNamePattern = /^[a-z0-9-]{1,64}$/i;
// Set by the Cloudflare edge in front of Render; other ingresses must configure their own header.
const defaultPeerHeader = "cf-connecting-ip";
const reservedPeerHeaders = new Set([
  "authorization",
  "cookie",
  "host",
  "origin",
  "content-type",
  "x-portfolio-conversation-peer",
]);

type Configuration = { backendOrigin: string; token: string; peer: string };

// Missing or invalid server configuration, including trusted peer metadata, fails closed.
function readConfiguration(request: Request): Configuration | null {
  const backendOrigin = parseOrigin(process.env.PORTFOLIO_API_URL);
  const token = process.env.CONVERSATION_PROXY_TOKEN?.trim();
  const peerHeader = (process.env.CONVERSATION_TRUSTED_PEER_HEADER ?? defaultPeerHeader)
    .trim()
    .toLowerCase();
  if (!backendOrigin || !token || !peerHeader) return null;
  if (!headerNamePattern.test(peerHeader) || reservedPeerHeaders.has(peerHeader)) return null;
  const peer = request.headers.get(peerHeader)?.trim();
  if (!peer || isIP(peer) === 0) return null;
  return { backendOrigin, token, peer };
}

function parseOrigin(value: string | undefined): string | null {
  if (!value) return null;
  try {
    const url = new URL(value);
    if (!(["http:", "https:"] as string[]).includes(url.protocol) || url.username || url.password) {
      return null;
    }
    return url.origin;
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return null;
  }
}

function isSameOrigin(request: Request): boolean {
  const site = request.headers.get("sec-fetch-site");
  const origin = request.headers.get("origin");
  if (site !== null && site !== "same-origin") return false;
  if (origin === null) return site === "same-origin";
  try {
    return new URL(origin).host === (request.headers.get("host") ?? new URL(request.url).host);
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return false;
  }
}

function json(body: unknown): Response {
  return new Response(JSON.stringify(body), {
    headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
  });
}

function readRetryAfter(response: Response): string | null {
  const value = response.headers.get("Retry-After");
  if (!value || !/^\d{1,4}$/.test(value)) return null;
  const seconds = Number(value);
  return seconds >= 1 && seconds <= maximumRetrySeconds ? String(seconds) : null;
}

async function readBoundedBody(request: Request): Promise<ArrayBuffer | null> {
  const declaredLength = Number(request.headers.get("content-length") ?? "0");
  if (!Number.isFinite(declaredLength) || declaredLength > maximumRequestBytes) return null;
  if (!request.body) return new ArrayBuffer(0);

  const reader = request.body.getReader();
  const chunks: Uint8Array[] = [];
  let total = 0;
  while (true) {
    const chunk = await reader.read();
    if (chunk.done) break;
    total += chunk.value.byteLength;
    if (total > maximumRequestBytes) {
      await reader.cancel();
      return null;
    }
    chunks.push(chunk.value);
  }

  const body = new ArrayBuffer(total);
  const bytes = new Uint8Array(body);
  let offset = 0;
  for (const chunk of chunks) {
    bytes.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return body;
}

function isJson(bytes: ArrayBuffer): boolean {
  try {
    JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(bytes));
    return true;
  } catch (error: unknown) {
    if (!(error instanceof SyntaxError || error instanceof TypeError)) throw error;
    return false;
  }
}

type Upstream = { problem: Response } | { problem: null; status: number; text: string };

type BackendCall = {
  version?: ConversationVersion;
  body?: ArrayBuffer;
  accept?: string;
  signal?: AbortSignal;
};

function fetchBackend(
  request: Request,
  configuration: Configuration,
  path: string,
  method: "GET" | "POST" | "DELETE",
  { version = 1, body, accept = "application/json", signal }: BackendCall,
): Promise<Response> {
  const headers = new Headers({
    Accept: accept,
    Authorization: `Bearer ${configuration.token}`,
    "X-Portfolio-Conversation-Peer": configuration.peer,
  });
  if (version === 2) headers.set(conversationVersionHeader, "2");
  if (body) headers.set("Content-Type", "application/json");

  const signals = [request.signal, AbortSignal.timeout(upstreamTimeoutMilliseconds)];
  return fetch(new URL(path, configuration.backendOrigin), {
    method,
    headers,
    body,
    cache: "no-store",
    redirect: "manual",
    signal: AbortSignal.any(signal ? [...signals, signal] : signals),
  });
}

async function callBackend(
  request: Request,
  configuration: Configuration,
  path: string,
  method: "GET" | "POST" | "DELETE",
  call: BackendCall = {},
): Promise<Upstream> {
  try {
    const response = await fetchBackend(request, configuration, path, method, call);
    return await readUpstream(response, call.version ?? 1);
  } catch (error: unknown) {
    return { problem: problem(isTimeout(error) ? "timeout" : "unavailable") };
  }
}

async function readUpstream(response: Response, version: ConversationVersion): Promise<Upstream> {
  const text = await response.text();
  if (text.length > maximumResponseCharacters) return { problem: problem("unavailable") };
  if (!response.ok) return { problem: mapUpstreamFailure(response, text, version) };
  return { problem: null, status: response.status, text };
}
function parseJson(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch (error: unknown) {
    if (!(error instanceof SyntaxError)) throw error;
    return null;
  }
}

function mapUpstreamFailure(
  response: Response,
  text: string,
  version: ConversationVersion,
): Response {
  const body = parseJson(text);
  const failure = conversationFailureFromProblem(body) ?? "unavailable";
  const retryAfter = readRetryAfter(response);
  return problem(
    failure,
    failure === "busy" ? (retryAfter ?? String(defaultBusyRetrySeconds)) : retryAfter,
    version === 2 ? conversationFailureDetails(body) : {},
  );
}

// Only the fixed supported value is ever forwarded.
function readVersion(request: Request): ConversationVersion | null {
  const value = request.headers.get(conversationVersionHeader);
  if (value === null) return 1;
  return value === "2" ? 2 : null;
}

export async function proxyStatus(request: Request): Promise<Response> {
  const configuration = readConfiguration(request);
  const version = readVersion(request);
  if (!configuration || version === null) return json({ available: false });
  const upstream = await callBackend(request, configuration, "/api/conversations/status", "GET", {
    version,
  });
  if (upstream.problem) return json({ available: false });
  const body = parseJson(upstream.text);
  const current = version === 2 ? conversationStatusV2Schema.safeParse(body) : null;
  if (current?.success) return json(current.data);
  const parsed = conversationStatusSchema.safeParse(body);
  return json({ available: parsed.success && parsed.data.available });
}

export async function proxyMessage(request: Request): Promise<Response> {
  if (!isSameOrigin(request)) return problem("forbidden");
  const configuration = readConfiguration(request);
  if (!configuration) return problem("unavailable");

  const version = readVersion(request);
  if (version === null) return problem("invalid_request");

  const contentType = request.headers.get("content-type")?.split(";")[0]?.trim().toLowerCase();
  const body = await readBoundedBody(request);
  if (body === null) return problem("message_too_large");
  if (contentType !== "application/json" || !isJson(body)) return problem("invalid_request");

  const isStreamRequested =
    version === 2 && request.headers.get("accept")?.trim() === conversationStreamType;
  const upstreamAbort = new AbortController();
  let upstream: Upstream;
  try {
    const response = await fetchBackend(
      request,
      configuration,
      "/api/conversations/messages",
      "POST",
      {
        version,
        body,
        accept: isStreamRequested ? conversationStreamType : undefined,
        signal: upstreamAbort.signal,
      },
    );
    const type = response.headers.get("content-type") ?? "";
    if (
      isStreamRequested &&
      response.ok &&
      response.body &&
      type.startsWith(conversationStreamType)
    ) {
      return relayStream(response.body, upstreamAbort);
    }
    upstream = await readUpstream(response, version);
  } catch (error: unknown) {
    return problem(isTimeout(error) ? "timeout" : "unavailable");
  }
  if (upstream.problem) return upstream.problem;
  const answer = parseConversationResponse(parseJson(upstream.text), version);
  return answer ? json(answer) : problem("unavailable");
}
export async function proxyReset(request: Request, conversationId: string): Promise<Response> {
  if (!isSameOrigin(request)) return problem("forbidden");
  const configuration = readConfiguration(request);
  if (!configuration) return problem("unavailable");
  if (!guidPattern.test(conversationId)) return problem("invalid_request");

  const upstream = await callBackend(
    request,
    configuration,
    `/api/conversations/${conversationId}`,
    "DELETE",
  );
  if (upstream.problem) return upstream.problem;
  return upstream.status === 204
    ? new Response(null, { status: 204, headers: { "Cache-Control": "no-store" } })
    : problem("unavailable");
}
