import { afterEach, describe, expect, it, vi } from "vitest";
import {
  getConversationCapabilities,
  resetConversation,
  sendConversationMessage,
} from "./conversation-api";

const requestId = "f4d859ed-1ee5-4f85-9e95-7e6a63710c90";
const conversationId = "c1fd117d-1c96-4224-9f31-b552541ab0e8";
const request = { requestId, conversationId: null, locale: "en", message: "Hello?" } as const;
const answer = {
  conversationId,
  requestId,
  outcome: "supported",
  answer: "Synthetic answer.",
  sources: [],
  events: [{ type: "response", status: "completed" }],
};

function stubFetch(response: Response | Error) {
  const fetchMock = vi.fn(() =>
    response instanceof Error ? Promise.reject(response) : Promise.resolve(response),
  );
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function json(body: unknown, init?: ResponseInit) {
  return new Response(JSON.stringify(body), {
    headers: { "Content-Type": "application/json" },
    ...init,
  });
}

afterEach(() => vi.unstubAllGlobals());

const unavailable = { available: false, version: 1, streaming: false };

describe("getConversationCapabilities", () => {
  it("negotiates version 2 on the fixed same-origin path", async () => {
    const fetchMock = stubFetch(
      json({ available: true, contractVersion: 2, streamingAvailable: false }),
    );
    expect(await getConversationCapabilities()).toEqual({
      available: true,
      version: 2,
      streaming: false,
    });
    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe("/api/conversations/status");
    expect(init.method).toBe("GET");
    expect(init.cache).toBe("no-store");
    expect(init.credentials).toBe("omit");
    expect(new Headers(init.headers).get("x-portfolio-conversation-version")).toBe("2");
  });

  it("falls back to version 1 when the server does not advertise a version", async () => {
    stubFetch(json({ available: true }));
    expect(await getConversationCapabilities()).toEqual({ ...unavailable, available: true });
  });

  it.each([
    ["unavailable status", json({ available: false })],
    ["server error", json({}, { status: 503 })],
    ["malformed body", json({ available: "yes" })],
    ["unknown contract", json({ available: true, contractVersion: 3, streamingAvailable: true })],
    ["non-json body", new Response("nope")],
    ["network failure", new TypeError("offline")],
  ])("fails closed on %s", async (_name, response) => {
    stubFetch(response);
    expect(await getConversationCapabilities()).toEqual(unavailable);
  });
});

describe("sendConversationMessage", () => {
  it("posts validated JSON and returns a typed response", async () => {
    const fetchMock = stubFetch(json(answer));
    const result = await sendConversationMessage(request);
    expect(result).toEqual({ ok: true, response: { ...answer } });
    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe("/api/conversations/messages");
    expect(init.method).toBe("POST");
    expect(init.headers).toEqual({
      "Content-Type": "application/json",
      Accept: "application/json",
    });
    expect(JSON.parse(init.body as string)).toEqual(request);
  });

  it("requests version 2 explicitly and keeps the answer when an extension is invalid", async () => {
    const fetchMock = stubFetch(json({ ...answer, presentations: [{ kind: "html" }] }));
    expect(await sendConversationMessage(request, undefined, { version: 2 })).toEqual({
      ok: true,
      response: answer,
    });
    const [, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(new Headers(init.headers).get("x-portfolio-conversation-version")).toBe("2");
  });

  it("does not call the network for an invalid request", async () => {
    const fetchMock = stubFetch(json(answer));
    const result = await sendConversationMessage({ ...request, message: "   " });
    expect(result).toEqual({ ok: false, failure: "invalid_request", retryAfterSeconds: null });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    [400, "conversation.invalid_request", "invalid_request"],
    [413, "conversation.message_too_large", "message_too_large"],
    [404, "conversation.session_expired", "session_expired"],
    [409, "conversation.request_in_progress", "request_in_progress"],
    [429, "conversation.rate_limited", "rate_limited"],
    [503, "conversation.unavailable", "unavailable"],
    [504, "conversation.timeout", "timeout"],
  ])("maps %i %s to %s", async (status, code, failure) => {
    stubFetch(json({ type: code, title: "ignored provider text", status, code }, { status }));
    expect(await sendConversationMessage(request)).toEqual({
      ok: false,
      failure,
      retryAfterSeconds: null,
    });
  });

  it("reads Retry-After for a busy response and defaults to five seconds", async () => {
    stubFetch(
      json({ code: "conversation.busy" }, { status: 503, headers: { "Retry-After": "12" } }),
    );
    expect(await sendConversationMessage(request)).toEqual({
      ok: false,
      failure: "busy",
      retryAfterSeconds: 12,
    });
    stubFetch(json({ code: "conversation.busy" }, { status: 503 }));
    expect(await sendConversationMessage(request)).toEqual({
      ok: false,
      failure: "busy",
      retryAfterSeconds: 5,
    });
  });

  it.each([
    ["unknown problem", json({ detail: "secret provider stack" }, { status: 500 })],
    ["unparsable error", new Response("<html>", { status: 502 })],
    ["invalid success body", json({ ...answer, outcome: "other" })],
    ["network failure", new TypeError("offline")],
  ])("reports unavailable for %s", async (_name, response) => {
    stubFetch(response);
    expect(await sendConversationMessage(request)).toEqual({
      ok: false,
      failure: "unavailable",
      retryAfterSeconds: null,
    });
  });

  it("rejects a response for another request", async () => {
    stubFetch(json({ ...answer, requestId: "11111111-1111-4111-8111-111111111111" }));
    expect(await sendConversationMessage(request)).toEqual({
      ok: false,
      failure: "unavailable",
      retryAfterSeconds: null,
    });
  });

  it("reports cancellation when the caller aborts", async () => {
    const controller = new AbortController();
    stubFetch(new DOMException("aborted", "AbortError"));
    controller.abort();
    expect(await sendConversationMessage(request, controller.signal)).toEqual({
      ok: false,
      failure: "cancelled",
      retryAfterSeconds: null,
    });
  });
});

describe("resetConversation", () => {
  it("deletes the encoded session path and reports success on 204", async () => {
    const fetchMock = stubFetch(new Response(null, { status: 204 }));
    expect(await resetConversation(conversationId)).toBe(true);
    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe(`/api/conversations/${conversationId}`);
    expect(init.method).toBe("DELETE");
  });

  it("does not call the network for a malformed identifier", async () => {
    const fetchMock = stubFetch(new Response(null, { status: 204 }));
    expect(await resetConversation("../status")).toBe(false);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([new Response(null, { status: 503 }), new TypeError("offline")])(
    "reports failure without throwing",
    async (response) => {
      stubFetch(response);
      expect(await resetConversation(conversationId)).toBe(false);
    },
  );
});

describe("event stream", () => {
  const encoder = new TextEncoder();
  const frame = (event: string, data: unknown) =>
    `event: ${event}\ndata: ${JSON.stringify(data)}\n\n`;
  const progress = (sequence: number, stage: string) => frame("progress", { sequence, stage });
  const result = (sequence: number, response: unknown = answer) =>
    frame("result", { sequence, response });

  function stream(...chunks: string[]) {
    return new Response(
      new ReadableStream({
        start(controller) {
          for (const chunk of chunks) controller.enqueue(encoder.encode(chunk));
          controller.close();
        },
      }),
      { headers: { "Content-Type": "text/event-stream" } },
    );
  }

  async function receive(response: Response | Error) {
    const fetchMock = stubFetch(response);
    const stages: string[] = [];
    const outcome = await sendConversationMessage(request, undefined, {
      version: 2,
      onStage: (stage) => stages.push(stage),
    });
    expect(fetchMock).toHaveBeenCalledTimes(1);
    return { outcome, stages, fetchMock };
  }

  const interrupted = { ok: false, failure: "interrupted", retryAfterSeconds: null };

  it("reports real stages and returns the validated result across chunk boundaries", async () => {
    const text = progress(1, "retrieving") + progress(2, "generating") + result(3);
    const { outcome, stages, fetchMock } = await receive(stream(text.slice(0, 25), text.slice(25)));
    expect(outcome).toEqual({ ok: true, response: answer });
    expect(stages).toEqual(["retrieving", "generating"]);
    const [, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(new Headers(init.headers).get("accept")).toBe("text/event-stream");
  });

  it("accepts an ordinary JSON answer to a stream request", async () => {
    expect((await receive(json(answer))).outcome).toEqual({ ok: true, response: answer });
  });

  it.each([
    ["the end without a terminal frame", [progress(1, "retrieving")]],
    ["an empty stream", []],
    ["an unknown stage", [progress(1, "thinking"), result(2)]],
    ["a repeated stage", [progress(1, "retrieving"), progress(2, "retrieving"), result(3)]],
    ["a sequence gap", [progress(1, "retrieving"), result(3)]],
    ["an unknown event", [frame("token", { sequence: 1, text: "partial" }), result(2)]],
    ["malformed data", ["event: result\ndata: {broken\n\n"]],
    ["an invalid answer", [result(1, { ...answer, answer: null })]],
    ["an oversized frame", [`event: progress\ndata: ${"x".repeat(70_000)}`]],
  ])("reports %s as an interruption without resending", async (_name, chunks) => {
    expect((await receive(stream(...chunks))).outcome).toEqual(interrupted);
  });

  it("ignores anything after the terminal frame", async () => {
    const { outcome, stages } = await receive(stream(result(1), progress(2, "retrieving")));
    expect(outcome).toEqual({ ok: true, response: answer });
    expect(stages).toEqual([]);
  });

  it("maps a terminal failure and its bounded hint", async () => {
    const failure = (details: object) =>
      stream(frame("failure", { sequence: 1, code: "conversation.busy", ...details }));
    expect(
      (await receive(failure({ failureCategory: "rateLimited", retryAfterSeconds: 42 }))).outcome,
    ).toEqual({ ok: false, failure: "provider_limited", retryAfterSeconds: 42 });
    expect(
      (await receive(failure({ failureCategory: "secret", retryAfterSeconds: 9999 }))).outcome,
    ).toEqual({ ok: false, failure: "busy", retryAfterSeconds: null });
  });

  it("distinguishes a lost connection from a cancellation", async () => {
    const broken = (error: Error) =>
      new Response(new ReadableStream({ pull: (controller) => controller.error(error) }), {
        headers: { "Content-Type": "text/event-stream" },
      });
    expect((await receive(broken(new TypeError("network")))).outcome).toEqual(interrupted);
    expect(
      (await receive(broken(new DOMException("aborted", "AbortError")))).outcome,
    ).toMatchObject({ failure: "cancelled" });
  });
});

describe("version 2 failures", () => {
  it.each([
    ["conversation.busy", "rateLimited", "provider_limited"],
    ["conversation.busy", "unavailable", "busy"],
    ["conversation.unavailable", "configuration", "configuration"],
    ["conversation.unavailable", "invalidRequest", "configuration"],
    ["conversation.unavailable", "unavailable", "unavailable"],
    ["conversation.unavailable", "timeout", "timeout"],
    ["conversation.timeout", "timeout", "timeout"],
  ])("shows %s in category %s as %s", async (code, failureCategory, failure) => {
    stubFetch(json({ code, failureCategory, retryAfterSeconds: 9 }, { status: 503 }));
    expect(await sendConversationMessage(request, undefined, { version: 2 })).toEqual({
      ok: false,
      failure,
      retryAfterSeconds: 9,
    });
  });
});
