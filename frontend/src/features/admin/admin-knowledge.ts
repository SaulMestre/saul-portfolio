import { z } from "zod";

// .NET Guid values may not carry RFC UUID version or variant bits.
const guidSchema = z.guid();

export const adminKnowledgeImportSchema = z.object({
  documentId: guidSchema,
  revisionId: guidSchema,
  code: z.literal("imported"),
});

export const adminKnowledgeRevisionSchema = z.object({
  documentId: guidSchema,
  revisionId: guidSchema,
  revisionNumber: z.number().int().positive(),
  title: z.string().min(1).max(200),
  locale: z.enum(["es", "en"]),
  sourceReference: z.string().min(1).max(2000),
  contentHash: z.string().regex(/^[0-9a-f]{64}$/),
  createdAt: z.string().datetime({ offset: true }),
  approvedAt: z.string().datetime({ offset: true }).nullable(),
  indexedAt: z.string().datetime({ offset: true }).nullable(),
  isPublished: z.boolean(),
  content: z.string().min(1),
});

export const adminProblemSchema = z.object({
  code: z.string(),
});

export const adminKnowledgeLifecycleSchema = z.object({
  documentId: guidSchema,
  revisionId: guidSchema.nullable().optional(),
  code: z.string(),
});

export const adminKnowledgeDocumentSummarySchema = z.object({
  documentId: guidSchema,
  title: z.string().min(1).max(200),
  locale: z.enum(["es", "en"]),
  activeRevisionId: guidSchema.nullable(),
  activeRevisionNumber: z.number().int().positive().nullable(),
  latestRevisionId: guidSchema,
  latestRevisionNumber: z.number().int().positive(),
  latestRevisionState: z.enum(["draft", "approved", "indexed", "published"]),
  publicationStatus: z.enum(["not_published", "published", "retracted"]),
  createdAt: z.string().datetime({ offset: true }),
  approvedAt: z.string().datetime({ offset: true }).nullable(),
  indexedAt: z.string().datetime({ offset: true }).nullable(),
});

export const adminKnowledgeDocumentListSchema = z.object({
  items: z.array(adminKnowledgeDocumentSummarySchema).max(50),
  nextCursor: z.string().min(1).nullable(),
  previousCursor: z.string().min(1).nullable(),
});
