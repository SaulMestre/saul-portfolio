import { z } from "zod";
import {
  projectDetailSchema,
  projectListSchema,
  projectSummarySchema,
  projectTechnologiesSchema,
} from "../projects/project-contract";

// An absent header selects version 1, whose shape never changes.
export const conversationVersionHeader = "X-Portfolio-Conversation-Version";
export type ConversationVersion = 1 | 2;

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

export const conversationFailureCategories = [
  "rateLimited",
  "unavailable",
  "timeout",
  "configuration",
  "invalidRequest",
] as const;
export const conversationStages = ["retrieving", "generating", "validating"] as const;

export const maximumMessageLength = 1000;
const maximumAnswerLength = 4000;
const maximumSources = 10;
const maximumEvents = 10;
const maximumUrlLength = 2048;
const maximumRetryHintSeconds = 300;
const maximumPresentations = 2;
const maximumPresentedProjects = 5;
const maximumPresentationBytes = 32 * 1024;

export type ConversationOutcome = (typeof conversationOutcomes)[number];
export type ConversationFailure = (typeof conversationFailures)[number];
export type ConversationFailureCategory = (typeof conversationFailureCategories)[number];
export type ConversationStage = (typeof conversationStages)[number];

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

const sourceGroupSchema = z.strictObject({
  documentId: z.guid(),
  revisionId: z.guid(),
  title: z.string().min(1).max(300),
  locale: z.enum(conversationLocales),
  url: z.string().max(maximumUrlLength).nullable().optional(),
  passageIds: z.array(z.guid()).min(1).max(maximumSources),
});

const presentationSchema = z.discriminatedUnion("kind", [
  z.strictObject({
    version: z.literal(1),
    kind: z.literal("projectList"),
    data: projectListSchema.extend({
      projects: z.array(projectSummarySchema).min(1).max(maximumPresentedProjects),
    }),
  }),
  z.strictObject({
    version: z.literal(1),
    kind: z.literal("projectDetail"),
    data: projectDetailSchema,
  }),
  z.strictObject({
    version: z.literal(1),
    kind: z.literal("technologies"),
    data: z.strictObject({
      projects: z.array(projectTechnologiesSchema).min(1).max(maximumPresentedProjects),
    }),
  }),
]);

export const conversationStatusSchema = z.strictObject({ available: z.boolean() });
export const conversationStatusV2Schema = conversationStatusSchema.extend({
  contractVersion: z.literal(2),
  streamingAvailable: z.boolean(),
});

export type ConversationRequest = z.infer<typeof conversationRequestSchema>;
export type ConversationSource = z.infer<typeof sourceSchema>;
export type ConversationEvent = z.infer<typeof eventSchema>;
export type ConversationSourceGroup = z.infer<typeof sourceGroupSchema>;
export type ConversationPresentation = z.infer<typeof presentationSchema>;
export type ConversationResponse = z.infer<typeof conversationResponseSchema> & {
  sourceGroups?: readonly ConversationSourceGroup[];
  presentations?: readonly ConversationPresentation[];
  clarification?: "subject";
};

/**
 * The core is always strict. Each version 2 extension is validated on its own and omitted when invalid, so a
 * malformed view never hides a valid answer.
 */
export function parseConversationResponse(
  value: unknown,
  version: ConversationVersion,
): ConversationResponse | null {
  if (version === 1 || typeof value !== "object" || value === null) {
    return conversationResponseSchema.safeParse(value).data ?? null;
  }
  const { sourceGroups, presentations, clarification, ...rest } = value as Record<string, unknown>;
  const core = conversationResponseSchema.safeParse(rest);
  if (!core.success) return null;

  const response: ConversationResponse = { ...core.data };
  const groups = parseSourceGroups(sourceGroups, core.data.sources);
  const views = core.data.outcome === "supported" ? parsePresentations(presentations) : [];
  if (groups.length > 0) response.sourceGroups = groups;
  if (views.length > 0) response.presentations = views;
  if (clarification === "subject" && core.data.outcome === "insufficient_knowledge") {
    response.clarification = clarification;
  }
  return response;
}

// Groups replace the source list on screen, so they must cover exactly the validated citations.
function parseSourceGroups(
  value: unknown,
  sources: readonly ConversationSource[],
): ConversationSourceGroup[] {
  const parsed = z.array(sourceGroupSchema).max(maximumSources).safeParse(value);
  if (!parsed.success) return [];
  const passages = parsed.data.flatMap((group) => group.passageIds);
  const cited = new Set(sources.map((source) => source.id));
  const isExact =
    passages.length === cited.size &&
    new Set(passages).size === passages.length &&
    passages.every((id) => cited.has(id));
  return isExact ? parsed.data : [];
}

function parsePresentations(value: unknown): ConversationPresentation[] {
  if (!Array.isArray(value) || value.length > maximumPresentations) return [];
  const views = value.flatMap((item: unknown) => presentationSchema.safeParse(item).data ?? []);
  const bytes = new TextEncoder().encode(JSON.stringify(views.map((view) => view.data))).length;
  return bytes <= maximumPresentationBytes ? views : [];
}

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

const failureDetailsSchema = z.object({
  failureCategory: z.enum(conversationFailureCategories).optional().catch(undefined),
  retryAfterSeconds: z.int().min(1).max(maximumRetryHintSeconds).optional().catch(undefined),
});

export type ConversationFailureDetails = z.infer<typeof failureDetailsSchema>;

/** Reads the optional version 2 members of a problem; anything unexpected is treated as absent. */
export function conversationFailureDetails(problem: unknown): ConversationFailureDetails {
  return failureDetailsSchema.safeParse(problem).data ?? {};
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
