import { describe, expect, it } from "vitest";
import {
  conversationFailureFromProblem,
  conversationRequestSchema,
  conversationResponseSchema,
  conversationStatusSchema,
  isSafeCitationUrl,
  parseConversationResponse,
} from "./conversation-schema";

const requestId = "f4d859ed-1ee5-4f85-9e95-7e6a63710c90";
const conversationId = "c1fd117d-1c96-4224-9f31-b552541ab0e8";
const sourceId = "41bfbb03-0d0a-4a56-a0cf-31a66b08f04b";

const supported = {
  conversationId,
  requestId,
  outcome: "supported",
  answer: "A synthetic grounded answer.",
  sources: [{ id: sourceId, title: "Synthetic overview", locale: "en", url: null }],
  events: [{ type: "knowledge", status: "supported" }],
};

describe("conversationRequestSchema", () => {
  const valid = { requestId, conversationId: null, locale: "en", message: "What do you build?" };

  it("accepts a first message and a follow-up", () => {
    expect(conversationRequestSchema.safeParse(valid).success).toBe(true);
    expect(conversationRequestSchema.safeParse({ ...valid, conversationId }).success).toBe(true);
  });

  it.each([
    ["blank message", { message: "  \n " }],
    ["oversized message", { message: "a".repeat(1001) }],
    ["unknown locale", { locale: "fr" }],
    ["non-uuid request", { requestId: "abc" }],
    ["non-uuid conversation", { conversationId: "abc" }],
    ["unexpected field", { role: "system" }],
  ])("rejects %s", (_name, override) => {
    expect(conversationRequestSchema.safeParse({ ...valid, ...override }).success).toBe(false);
  });

  it("accepts a message at the 1000 character limit", () => {
    expect(
      conversationRequestSchema.safeParse({ ...valid, message: "a".repeat(1000) }).success,
    ).toBe(true);
  });
});

describe("conversationResponseSchema", () => {
  it("accepts a supported response", () => {
    expect(conversationResponseSchema.safeParse(supported).success).toBe(true);
  });

  it.each(["insufficient_knowledge", "out_of_scope", "restricted", "unavailable"])(
    "accepts %s with a null answer",
    (outcome) => {
      const parsed = conversationResponseSchema.safeParse({
        ...supported,
        outcome,
        answer: null,
        sources: [],
        events: [{ type: "scope", status: "out_of_scope" }],
      });
      expect(parsed.success).toBe(true);
    },
  );

  it.each([
    ["unknown outcome", { outcome: "maybe" }],
    ["supported without answer", { answer: null }],
    ["non-supported with an answer", { outcome: "restricted" }],
    ["oversized answer", { answer: "a".repeat(4001) }],
    ["too many sources", { sources: Array.from({ length: 11 }, () => supported.sources[0]) }],
    ["source with extra field", { sources: [{ ...supported.sources[0], text: "private" }] }],
    ["source without uuid", { sources: [{ ...supported.sources[0], id: "x" }] }],
    ["unknown event type", { events: [{ type: "reasoning", status: "supported" }] }],
    ["event with extra field", { events: [{ type: "scope", status: "in_scope", why: "x" }] }],
    ["extra top-level field", { debug: true }],
  ])("rejects %s", (_name, override) => {
    expect(conversationResponseSchema.safeParse({ ...supported, ...override }).success).toBe(false);
  });
});

describe("conversationStatusSchema", () => {
  it("accepts only an availability boolean", () => {
    expect(conversationStatusSchema.safeParse({ available: true }).success).toBe(true);
    expect(conversationStatusSchema.safeParse({ available: "yes" }).success).toBe(false);
    expect(conversationStatusSchema.safeParse({ available: true, provider: "x" }).success).toBe(
      false,
    );
  });
});

describe("conversationFailureFromProblem", () => {
  it.each([
    [{ code: "conversation.busy" }, "busy"],
    [{ type: "conversation.session_expired" }, "session_expired"],
    [{ type: "https://example.test/problems/conversation.rate_limited" }, "rate_limited"],
    [{ code: "conversation.invalid_request" }, "invalid_request"],
    [{ code: "conversation.message_too_large" }, "message_too_large"],
    [{ code: "conversation.request_in_progress" }, "request_in_progress"],
    [{ code: "conversation.timeout" }, "timeout"],
    [{ code: "conversation.unavailable" }, "unavailable"],
    [{ code: "conversation.proxy_unauthorized" }, "unavailable"],
    [{ code: "something.else" }, null],
    [{}, null],
    ["text", null],
    [null, null],
  ])("maps %j to %s", (problem, expected) => {
    expect(conversationFailureFromProblem(problem)).toBe(expected);
  });
});

describe("isSafeCitationUrl", () => {
  it.each(["https://example.test/a?b=1", "http://example.test/a", "/projects/synthetic"])(
    "allows %s",
    (url) => expect(isSafeCitationUrl(url)).toBe(true),
  );

  it.each([
    null,
    "",
    "javascript:alert(1)",
    "data:text/html,x",
    "//evil.test/x",
    "/\\evil.test",
    "https://user:pass@example.test/",
    "relative/path",
    "ftp://example.test/",
    " https://example.test/",
    "https://exa mple.test/",
  ])("rejects %s", (url) => expect(isSafeCitationUrl(url)).toBe(false));
});

describe("parseConversationResponse", () => {
  const project = { id: "alpha", title: "Alpha", summary: "S" };
  const detail = { ...project, detail: "D", technologies: ["React"] };
  const group = {
    documentId: conversationId,
    revisionId: requestId,
    title: "Synthetic overview",
    locale: "en",
    passageIds: [sourceId],
  };
  const list = { version: 1, kind: "projectList", data: { locale: "en", projects: [project] } };

  it("keeps version 1 strict even when extensions are present", () => {
    expect(parseConversationResponse(supported, 1)).toEqual(supported);
    expect(parseConversationResponse({ ...supported, sourceGroups: [group] }, 1)).toBeNull();
  });

  it("accepts a legacy body and every valid extension in version 2", () => {
    expect(parseConversationResponse(supported, 2)).toEqual(supported);
    const extended = {
      ...supported,
      sourceGroups: [group],
      presentations: [list, { version: 1, kind: "projectDetail", data: detail }],
    };
    expect(parseConversationResponse(extended, 2)).toEqual(extended);
  });

  it("still rejects an invalid core or an unknown field in version 2", () => {
    expect(parseConversationResponse({ ...supported, answer: null }, 2)).toBeNull();
    expect(parseConversationResponse({ ...supported, reasoning: "x" }, 2)).toBeNull();
    expect(parseConversationResponse("text", 2)).toBeNull();
  });

  it.each([
    ["an uncited passage", { sourceGroups: [{ ...group, passageIds: [requestId] }] }],
    ["a repeated passage", { sourceGroups: [group, group] }],
    ["private fields", { sourceGroups: [{ ...group, text: "private" }] }],
    ["an unknown kind", { presentations: [{ ...list, kind: "html", data: "<b>x</b>" }] }],
    ["an unknown version", { presentations: [{ ...list, version: 2 }] }],
    ["an empty list", { presentations: [{ ...list, data: { locale: "en", projects: [] } }] }],
    [
      "an unsafe link",
      {
        presentations: [
          { version: 1, kind: "projectDetail", data: { ...detail, href: "javascript:alert(1)" } },
        ],
      },
    ],
    ["too many views", { presentations: [list, list, list] }],
    ["a clarification of an answered question", { clarification: "subject" }],
  ])("omits %s and keeps the answer", (_name, extension) => {
    expect(parseConversationResponse({ ...supported, ...extension }, 2)).toEqual(supported);
  });

  it("omits views above the payload budget", () => {
    const large = { ...detail, detail: "ñ".repeat(4000), summary: "ñ".repeat(400) };
    const views = [{ version: 1, kind: "projectDetail", data: large }];
    expect(
      parseConversationResponse({ ...supported, presentations: views }, 2)?.presentations,
    ).toHaveLength(1);
    const heavy = {
      version: 1,
      kind: "projectList",
      data: {
        locale: "en",
        projects: Array.from({ length: 5 }, (_, index) => ({
          ...project,
          id: `alpha-${index}`,
          href: `https://example.com/${"a".repeat(7000)}`,
        })),
      },
    };
    expect(
      parseConversationResponse({ ...supported, presentations: [heavy] }, 2)?.presentations,
    ).toBeUndefined();
  });
});
