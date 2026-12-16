import { afterEach, describe, expect, it, vi } from "vitest";
import {
  getConversationStatus,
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

describe("getConversationStatus", () => {
  it("reads availability from the fixed same-origin path", async () => {
    const fetchMock = stubFetch(json({ available: true }));
    expect(await getConversationStatus()).toBe(true);
    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe("/api/conversations/status");
    expect(init.method).toBe("GET");
    expect(init.cache).toBe("no-store");
    expect(init.credentials).toBe("omit");
  });

  it.each([
    ["unavailable status", json({ available: false })],
    ["server error", json({}, { status: 503 })],
    ["malformed body", json({ available: "yes" })],
    ["non-json body", new Response("nope")],
    ["network failure", new TypeError("offline")],
  ])("fails closed on %s", async (_name, response) => {
    stubFetch(response);
    expect(await getConversationStatus()).toBe(false);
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
