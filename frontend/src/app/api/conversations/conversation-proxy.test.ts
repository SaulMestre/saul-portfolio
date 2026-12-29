import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { DELETE } from "./[conversationId]/route";
import { POST } from "./messages/route";
import { GET } from "./status/route";

const conversationId = "c1fd117d-1c96-4224-9f31-b552541ab0e8";
const requestId = "f4d859ed-1ee5-4f85-9e95-7e6a63710c90";
const host = "portfolio.example.test";
const validBody = JSON.stringify({ requestId, conversationId: null, locale: "en", message: "Hi?" });
const upstreamAnswer = {
  conversationId,
  requestId,
  outcome: "supported",
  answer: "Synthetic answer.",
  sources: [],
  events: [{ type: "response", status: "completed" }],
};

function configure(overrides: Record<string, string> = {}) {
  vi.stubEnv("PORTFOLIO_API_URL", "https://backend.internal.test/ignored?x=1");
  vi.stubEnv("CONVERSATION_PROXY_TOKEN", "synthetic-proxy-token");
  vi.stubEnv("CONVERSATION_TRUSTED_PEER_HEADER", "X-Trusted-Peer");
  for (const [name, value] of Object.entries(overrides)) vi.stubEnv(name, value);
}

function browserRequest(
  path: string,
  init: RequestInit = {},
  headers: Record<string, string> = {},
) {
  return new Request(`https://${host}${path}`, {
    ...init,
    headers: {
      host,
      origin: `https://${host}`,
      "sec-fetch-site": "same-origin",
      "content-type": "application/json",
      "x-trusted-peer": "203.0.113.7",
      ...headers,
    },
  });
}

const post = (body: string = validBody, headers: Record<string, string> = {}) =>
  browserRequest("/api/conversations/messages", { method: "POST", body }, headers);

function stubUpstream(response: Response | Error = Response.json(upstreamAnswer)) {
  const fetchMock = vi.fn<typeof fetch>(() =>
    response instanceof Response ? Promise.resolve(response) : Promise.reject(response),
  );
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const idContext = (id: string) => ({ params: Promise.resolve({ conversationId: id }) });
const reset = (headers: Record<string, string> = {}, id = conversationId) =>
  DELETE(browserRequest(`/api/conversations/${id}`, { method: "DELETE" }, headers), idContext(id));

async function problemCode(response: Response) {
  return ((await response.json()) as { code: string }).code;
}

beforeEach(configure);
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

describe("status route", () => {
  it("reports availability from the backend through the fixed destination with server credentials", async () => {
    const fetchMock = stubUpstream(Response.json({ available: true }));
    const response = await GET(browserRequest("/api/conversations/status"));
    expect(await response.json()).toEqual({ available: true });
    const [url, init] = fetchMock.mock.calls[0] as unknown as [URL, RequestInit];
    expect(String(url)).toBe("https://backend.internal.test/api/conversations/status");
    const headers = new Headers(init.headers);
    expect(headers.get("authorization")).toBe("Bearer synthetic-proxy-token");
    expect(headers.get("x-portfolio-conversation-peer")).toBe("203.0.113.7");
    expect(init.method).toBe("GET");
  });

  it.each([
    ["missing API origin", { PORTFOLIO_API_URL: "" }],
    ["missing token", { CONVERSATION_PROXY_TOKEN: "" }],
    ["missing trusted peer header name", { CONVERSATION_TRUSTED_PEER_HEADER: "" }],
    ["invalid trusted peer header name", { CONVERSATION_TRUSTED_PEER_HEADER: "bad header" }],
  ])("is unavailable without calling the backend when %s", async (_name, env) => {
    configure(env);
    const fetchMock = stubUpstream();
    const response = await GET(browserRequest("/api/conversations/status"));
    expect(await response.json()).toEqual({ available: false });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("trusts only the hosting edge header when no peer header is configured", async () => {
    vi.stubEnv("CONVERSATION_TRUSTED_PEER_HEADER", undefined);
    const fetchMock = stubUpstream(Response.json({ available: true }));
    const response = await GET(
      browserRequest(
        "/api/conversations/status",
        {},
        { "cf-connecting-ip": "198.51.100.9", "x-forwarded-for": "192.0.2.1" },
      ),
    );
    expect(await response.json()).toEqual({ available: true });
    const [, init] = fetchMock.mock.calls[0] as unknown as [URL, RequestInit];
    expect(new Headers(init.headers).get("x-portfolio-conversation-peer")).toBe("198.51.100.9");
  });

  it("stays unavailable when the default edge header is absent", async () => {
    vi.stubEnv("CONVERSATION_TRUSTED_PEER_HEADER", undefined);
    const fetchMock = stubUpstream();
    const response = await GET(
      browserRequest("/api/conversations/status", {}, { "x-forwarded-for": "192.0.2.1" }),
    );
    expect(await response.json()).toEqual({ available: false });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["is absent", {}],
    ["is not an IP address", { "x-trusted-peer": "not-an-ip" }],
    ["is a forwarded list", { "x-trusted-peer": "203.0.113.7, 198.51.100.1" }],
  ])("is unavailable when the trusted peer %s", async (_name, headers) => {
    const fetchMock = stubUpstream();
    const request = new Request(`https://${host}/api/conversations/status`, { headers });
    expect(await (await GET(request)).json()).toEqual({ available: false });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["backend failure", new Response("secret", { status: 500 })],
    ["unauthorized", new Response(null, { status: 401 })],
    ["malformed body", Response.json({ available: "yes" })],
    ["network failure", new TypeError("connect ECONNREFUSED backend.internal.test")],
  ])("is unavailable on %s without leaking details", async (_name, upstream) => {
    stubUpstream(upstream);
    const response = await GET(browserRequest("/api/conversations/status"));
    expect(response.status).toBe(200);
    expect(await response.text()).toBe('{"available":false}');
  });

  it("returns only the availability flag", async () => {
    stubUpstream(Response.json({ available: true, provider: "secret" }));
    const response = await GET(browserRequest("/api/conversations/status"));
    expect(await response.json()).toEqual({ available: false });
  });
});

describe("version negotiation", () => {
  const versionTwo = { "x-portfolio-conversation-version": "2" };
  const capabilities = { available: true, contractVersion: 2, streamingAvailable: false };
  const status = (headers: Record<string, string>) =>
    GET(browserRequest("/api/conversations/status", {}, headers));

  it("forwards only the supported version and returns validated capabilities", async () => {
    const fetchMock = stubUpstream(Response.json(capabilities));
    expect(await (await status(versionTwo)).json()).toEqual(capabilities);
    const init = fetchMock.mock.calls[0]?.[1] as RequestInit;
    expect(new Headers(init.headers).get("x-portfolio-conversation-version")).toBe("2");
  });

  it("reports a legacy backend without inventing a version", async () => {
    stubUpstream(Response.json({ available: true }));
    expect(await (await status(versionTwo)).json()).toEqual({ available: true });
  });

  it("rejects unknown versions without calling the backend", async () => {
    const fetchMock = stubUpstream();
    const unknown = { "x-portfolio-conversation-version": "3" };
    expect(await (await status(unknown)).json()).toEqual({ available: false });
    expect((await POST(post(validBody, unknown))).status).toBe(400);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("drops an invalid extension but never relaxes the version 1 response", async () => {
    const extended = { ...upstreamAnswer, presentations: [{ kind: "html", data: "<script>" }] };
    stubUpstream(Response.json(extended));
    expect(await (await POST(post(validBody, versionTwo))).json()).toEqual(upstreamAnswer);
    stubUpstream(Response.json(extended));
    expect((await POST(post())).status).toBe(503);
  });
});

describe("event stream", () => {
  const streamHeaders = {
    "x-portfolio-conversation-version": "2",
    accept: "text/event-stream",
  };
  const encoder = new TextEncoder();
  const frame = (event: string, data: unknown) =>
    encoder.encode(`event: ${event}\ndata: ${JSON.stringify(data)}\n\n`);
  const upstream = (body: ReadableStream<Uint8Array>) =>
    new Response(body, {
      headers: { "Content-Type": "text/event-stream", "X-Internal": "secret" },
    });

  it("relays each validated frame before the upstream has finished", async () => {
    let source: ReadableStreamDefaultController<Uint8Array> | undefined;
    const fetchMock = stubUpstream(
      upstream(new ReadableStream({ start: (controller) => void (source = controller) })),
    );
    const response = await POST(post(validBody, streamHeaders));
    const reader = (response.body as ReadableStream<Uint8Array>).getReader();
    const read = async () => new TextDecoder().decode((await reader.read()).value);

    source?.enqueue(frame("progress", { sequence: 1, stage: "retrieving", debug: "secret" }));
    expect(await read()).toBe('event: progress\ndata: {"sequence":1,"stage":"retrieving"}\n\n');
    source?.enqueue(frame("result", { sequence: 2, response: upstreamAnswer }));
    expect(JSON.parse((await read()).split("data: ")[1] ?? "")).toEqual({
      sequence: 2,
      response: upstreamAnswer,
    });
    expect((await reader.read()).done).toBe(true);

    expect(response.headers.get("content-type")).toBe("text/event-stream");
    expect(response.headers.get("cache-control")).toContain("no-store");
    expect(response.headers.get("x-internal")).toBeNull();
    const init = fetchMock.mock.calls[0]?.[1] as RequestInit;
    expect(new Headers(init.headers).get("accept")).toBe("text/event-stream");
  });

  it("rebuilds failures from safe fields and drops invalid frames", async () => {
    const failure = {
      sequence: 1,
      code: "conversation.busy",
      title: "vendor secret",
      failureCategory: "rateLimited",
      retryAfterSeconds: 30,
    };
    stubUpstream(upstream(new Response(frame("failure", failure)).body!));
    const text = await (await POST(post(validBody, streamHeaders))).text();
    expect(JSON.parse(text.split("data: ")[1] ?? "")).toEqual({
      sequence: 1,
      type: "conversation.busy",
      title: "conversation.busy",
      status: 503,
      code: "conversation.busy",
      failureCategory: "rateLimited",
      retryAfterSeconds: 30,
    });

    stubUpstream(upstream(new Response(frame("token", { sequence: 1, text: "partial" })).body!));
    expect(await (await POST(post(validBody, streamHeaders))).text()).toBe("");
  });

  it("reports a deadline inside the stream and cancels the backend on disconnect", async () => {
    stubUpstream(
      upstream(
        new ReadableStream({
          pull: (controller) => controller.error(new DOMException("late", "TimeoutError")),
        }),
      ),
    );
    expect(await (await POST(post(validBody, streamHeaders))).text()).toContain(
      '"code":"conversation.timeout"',
    );

    const fetchMock = stubUpstream(upstream(new ReadableStream()));
    const response = await POST(post(validBody, streamHeaders));
    await response.body?.cancel();
    expect((fetchMock.mock.calls[0]?.[1] as RequestInit).signal?.aborted).toBe(true);
  });

  it("keeps ordinary problems and never requests a stream for version 1", async () => {
    stubUpstream(
      Response.json(
        { code: "conversation.session_expired", failureCategory: "unknown" },
        { status: 404 },
      ),
    );
    expect((await POST(post(validBody, streamHeaders))).status).toBe(404);
    const fetchMock = stubUpstream();
    await POST(post(validBody, { accept: "text/event-stream" }));
    const init = fetchMock.mock.calls[0]?.[1] as RequestInit;
    expect(new Headers(init.headers).get("accept")).toBe("application/json");
  });
});

describe("message route", () => {
  it("forwards a validated body with bearer auth and trusted peer metadata only", async () => {
    const fetchMock = stubUpstream();
    const response = await POST(
      post(validBody, {
        authorization: "Bearer attacker",
        forwarded: "for=198.51.100.9",
        "x-forwarded-for": "198.51.100.9",
        "x-forwarded-host": "evil.test",
        "x-portfolio-conversation-peer": "198.51.100.9",
        "x-portfolio-admin-proxy": "x",
        cookie: "session=secret",
        accept: "application/json",
      }),
    );
    expect(response.status).toBe(200);
    expect(await response.json()).toEqual(upstreamAnswer);

    const [url, init] = fetchMock.mock.calls[0] as unknown as [URL, RequestInit];
    expect(String(url)).toBe("https://backend.internal.test/api/conversations/messages");
    expect(init.method).toBe("POST");
    expect(init.redirect).toBe("manual");
    expect(init.signal).toBeInstanceOf(AbortSignal);
    const sent = new Headers(init.headers);
    expect([...sent.keys()].sort()).toEqual([
      "accept",
      "authorization",
      "content-type",
      "x-portfolio-conversation-peer",
    ]);
    expect(sent.get("authorization")).toBe("Bearer synthetic-proxy-token");
    expect(sent.get("x-portfolio-conversation-peer")).toBe("203.0.113.7");
    expect(new TextDecoder().decode(init.body as ArrayBuffer)).toBe(validBody);
  });

  it("returns only content type and no upstream headers", async () => {
    stubUpstream(
      Response.json(upstreamAnswer, {
        headers: { "Set-Cookie": "a=b", Server: "kestrel", "X-Internal": "1" },
      }),
    );
    const response = await POST(post());
    expect([...response.headers.keys()].sort()).toEqual(["cache-control", "content-type"]);
    expect(response.headers.get("content-type")).toContain("application/json");
  });

  it.each([
    ["missing API origin", { PORTFOLIO_API_URL: "" }],
    ["missing token", { CONVERSATION_PROXY_TOKEN: "" }],
    ["no trusted peer header configured", { CONVERSATION_TRUSTED_PEER_HEADER: "" }],
  ])("returns a safe unavailable problem when %s", async (_name, env) => {
    configure(env);
    const fetchMock = stubUpstream();
    const response = await POST(post());
    expect(response.status).toBe(503);
    expect(await problemCode(response)).toBe("conversation.unavailable");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("fails closed when no trusted peer metadata arrives", async () => {
    const fetchMock = stubUpstream();
    const request = new Request(`https://${host}/api/conversations/messages`, {
      method: "POST",
      body: validBody,
      headers: { host, origin: `https://${host}`, "content-type": "application/json" },
    });
    const response = await POST(request);
    expect(response.status).toBe(503);
    expect(await problemCode(response)).toBe("conversation.unavailable");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["foreign Origin", { origin: "https://evil.test" }],
    ["opaque Origin", { origin: "null" }],
    ["cross-site fetch metadata", { "sec-fetch-site": "cross-site" }],
    ["same-site fetch metadata", { "sec-fetch-site": "same-site", origin: `https://${host}` }],
    ["foreign Host header", { host: "other.example.test" }],
  ])("rejects %s", async (_name, headers) => {
    const fetchMock = stubUpstream();
    const response = await POST(post(validBody, headers));
    expect(response.status).toBe(403);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("rejects a request that carries neither Origin nor fetch metadata", async () => {
    const fetchMock = stubUpstream();
    const request = new Request(`https://${host}/api/conversations/messages`, {
      method: "POST",
      body: validBody,
      headers: { host, "content-type": "application/json", "x-trusted-peer": "203.0.113.7" },
    });
    expect((await POST(request)).status).toBe(403);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("accepts same-origin fetch metadata without an Origin header", async () => {
    stubUpstream();
    const request = new Request(`https://${host}/api/conversations/messages`, {
      method: "POST",
      body: validBody,
      headers: {
        host,
        "sec-fetch-site": "same-origin",
        "content-type": "application/json",
        "x-trusted-peer": "203.0.113.7",
      },
    });
    expect((await POST(request)).status).toBe(200);
  });

  it("rejects bodies over 4 KB by declared length and by streamed size", async () => {
    const fetchMock = stubUpstream();
    const big = JSON.stringify({ message: "a".repeat(9000) });
    const declared = await POST(post(big, { "content-length": "9000" }));
    expect(declared.status).toBe(413);
    expect(await problemCode(declared)).toBe("conversation.message_too_large");

    const streamed = await POST(post(big, { "content-length": "10" }));
    expect(streamed.status).toBe(413);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("rejects non-JSON content types and malformed JSON", async () => {
    const fetchMock = stubUpstream();
    const text = await POST(post(validBody, { "content-type": "text/plain" }));
    expect(text.status).toBe(400);
    expect(await problemCode(text)).toBe("conversation.invalid_request");
    expect((await POST(post("{not json"))).status).toBe(400);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    [400, "conversation.invalid_request", undefined],
    [404, "conversation.session_expired", undefined],
    [409, "conversation.request_in_progress", undefined],
    [429, "conversation.rate_limited", "30"],
    [503, "conversation.busy", "5"],
    [503, "conversation.unavailable", undefined],
    [504, "conversation.timeout", undefined],
  ])("maps backend %i %s to a safe problem", async (status, code, retryAfter) => {
    stubUpstream(
      Response.json(
        { type: code, title: "Provider exploded: key sk-secret", detail: "stack", status },
        {
          status,
          headers: { ...(retryAfter ? { "Retry-After": retryAfter } : {}), "X-Leak": "1" },
        },
      ),
    );
    const response = await POST(post());
    expect(response.status).toBe(status);
    const text = await response.text();
    expect(JSON.parse(text)).toEqual({ type: code, title: code, status, code });
    expect(text).not.toContain("sk-secret");
    expect(response.headers.get("retry-after")).toBe(retryAfter ?? null);
    expect(response.headers.get("x-leak")).toBeNull();
  });

  it("defaults Retry-After for busy and ignores invalid values", async () => {
    stubUpstream(
      Response.json(
        { code: "conversation.busy" },
        { status: 503, headers: { "Retry-After": "x" } },
      ),
    );
    expect((await POST(post())).headers.get("retry-after")).toBe("5");
  });

  it.each([
    ["proxy authentication failure", new Response(null, { status: 401 })],
    ["unknown error body", Response.json({ detail: "boom" }, { status: 500 })],
    ["html error", new Response("<html>stack</html>", { status: 502 })],
    ["invalid success body", Response.json({ ...upstreamAnswer, extra: "x" })],
    ["network failure", new TypeError("connect ECONNREFUSED backend.internal.test")],
  ])("maps %s to a generic unavailable problem", async (_name, upstream) => {
    stubUpstream(upstream);
    const response = await POST(post());
    expect(response.status).toBe(503);
    const text = await response.text();
    expect(JSON.parse(text).code).toBe("conversation.unavailable");
    expect(text).not.toMatch(/backend|ECONN|stack|boom/);
  });

  it("maps an upstream timeout to a timeout problem", async () => {
    stubUpstream(new DOMException("timed out", "TimeoutError"));
    const response = await POST(post());
    expect(response.status).toBe(504);
    expect(await problemCode(response)).toBe("conversation.timeout");
  });

  it("applies a 25 second upstream timeout and propagates browser aborts", async () => {
    const timeout = vi.spyOn(AbortSignal, "timeout");
    const fetchMock = stubUpstream();
    const controller = new AbortController();
    const request = new Request(`https://${host}/api/conversations/messages`, {
      method: "POST",
      body: validBody,
      signal: controller.signal,
      headers: {
        host,
        origin: `https://${host}`,
        "content-type": "application/json",
        "x-trusted-peer": "203.0.113.7",
      },
    });
    await POST(request);
    expect(timeout).toHaveBeenCalledWith(25_000);
    const init = fetchMock.mock.calls[0]?.[1] as RequestInit;
    const signal = init.signal as AbortSignal;
    expect(signal.aborted).toBe(false);
    controller.abort();
    expect(signal.aborted).toBe(true);
    timeout.mockRestore();
  });
});

describe("reset route", () => {
  it("forwards a delete for a valid conversation id and returns no content", async () => {
    const fetchMock = stubUpstream(new Response(null, { status: 204 }));
    const response = await reset({ "content-type": "text/plain" });
    expect(response.status).toBe(204);
    expect(await response.text()).toBe("");
    const [url, init] = fetchMock.mock.calls[0] as unknown as [URL, RequestInit];
    expect(String(url)).toBe(`https://backend.internal.test/api/conversations/${conversationId}`);
    expect(init.method).toBe("DELETE");
    expect(new Headers(init.headers).get("authorization")).toBe("Bearer synthetic-proxy-token");
    expect(init.body).toBeUndefined();
  });

  it.each(["not-a-uuid", "..%2Fstatus", "status", `${conversationId}/extra`])(
    "rejects invalid path parameter %s without calling the backend",
    async (id) => {
      const fetchMock = stubUpstream(new Response(null, { status: 204 }));
      const response = await reset({}, id);
      expect(response.status).toBe(400);
      expect(await problemCode(response)).toBe("conversation.invalid_request");
      expect(fetchMock).not.toHaveBeenCalled();
    },
  );

  it("enforces same origin and configuration", async () => {
    const fetchMock = stubUpstream(new Response(null, { status: 204 }));
    expect((await reset({ origin: "https://evil.test" })).status).toBe(403);
    configure({ CONVERSATION_PROXY_TOKEN: "" });
    expect((await reset()).status).toBe(503);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("maps backend failures to safe problems", async () => {
    stubUpstream(Response.json({ code: "conversation.rate_limited" }, { status: 429 }));
    const response = await reset();
    expect(response.status).toBe(429);
    stubUpstream(new Response(null, { status: 401 }));
    expect((await reset()).status).toBe(503);
  });
});
