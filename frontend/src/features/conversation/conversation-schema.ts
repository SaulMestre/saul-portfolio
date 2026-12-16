import { z } from "zod";

export const conversationLocales = ["en", "es"] as const;
export const conversationOutcomes = [
  "supported",
  "insufficient_knowledge",
  "out_of_scope",
  "restricted",
  "unavailable",
] as const;
export const conversationFailures = [
  "invalid_request",
  "message_too_large",
  "session_expired",
  "request_in_progress",
  "rate_limited",
  "busy",
  "unavailable",
  "timeout",
] as const;

export const maximumMessageLength = 1000;
const maximumAnswerLength = 4000;
const maximumSources = 10;
const maximumEvents = 10;
const maximumUrlLength = 2048;

export type ConversationOutcome = (typeof conversationOutcomes)[number];
export type ConversationFailure = (typeof conversationFailures)[number];

export const conversationRequestSchema = z.strictObject({
  requestId: z.guid(),
  conversationId: z.guid().nullable(),
  locale: z.enum(conversationLocales),
  message: z
    .string()
    .max(maximumMessageLength)
    .refine((value) => value.trim().length > 0),
});

const sourceSchema = z.strictObject({
  id: z.guid(),
  title: z.string().min(1).max(300),
  locale: z.enum(conversationLocales),
  url: z.string().max(maximumUrlLength).nullable(),
});

const eventSchema = z.strictObject({
  type: z.enum(["scope", "knowledge", "response"]),
  status: z.enum([
    "in_scope",
    "out_of_scope",
    "restricted",
    "supported",
    "insufficient",
    "unavailable",
    "completed",
    "cancelled",
  ]),
});

export const conversationResponseSchema = z
  .strictObject({
    conversationId: z.guid(),
    requestId: z.guid(),
    outcome: z.enum(conversationOutcomes),
    answer: z.string().max(maximumAnswerLength).nullable(),
    sources: z.array(sourceSchema).max(maximumSources),
    events: z.array(eventSchema).max(maximumEvents),
  })
  .refine((value) =>
    value.outcome === "supported"
      ? value.answer !== null && value.answer.trim().length > 0
      : value.answer === null,
  );

export const conversationStatusSchema = z.strictObject({ available: z.boolean() });

export type ConversationRequest = z.infer<typeof conversationRequestSchema>;
export type ConversationResponse = z.infer<typeof conversationResponseSchema>;
export type ConversationSource = z.infer<typeof sourceSchema>;

const problemSchema = z.looseObject({
  type: z.string().optional(),
  code: z.string().optional(),
});

export function conversationFailureFromProblem(problem: unknown): ConversationFailure | null {
  const parsed = problemSchema.safeParse(problem);
  if (!parsed.success) return null;
  for (const candidate of [parsed.data.code, parsed.data.type]) {
    const marker = "conversation.";
    const index = candidate?.lastIndexOf(marker) ?? -1;
    if (!candidate || index < 0) continue;
    const name = candidate.slice(index + marker.length);
    if (name === "proxy_unauthorized") return "unavailable";
    const failure = conversationFailures.find((value) => value === name);
    if (failure) return failure;
  }
  return null;
}

const unsafeUrlCharacters = /[\s\u0000-\u001f\u007f\\]/u;

// Only absolute http(s) URLs without credentials and root-relative same-origin paths are links.
export function isSafeCitationUrl(url: string | null): url is string {
  if (!url || url.length > maximumUrlLength || unsafeUrlCharacters.test(url)) return false;
  if (url.startsWith("/")) return !url.startsWith("//");
  try {
    const parsed = new URL(url);
    return (
      (parsed.protocol === "https:" || parsed.protocol === "http:") &&
      !parsed.username &&
      !parsed.password
    );
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return false;
  }
}
