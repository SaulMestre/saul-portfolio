import { z } from "zod";

export const projectIdSchema = z
  .string()
  .max(64)
  .regex(/^[a-z0-9]+(?:-[a-z0-9]+)*$/);
const text = (maximum: number) => z.string().trim().min(1).max(maximum);
const destination = z.url({ protocol: /^https$/ }).refine((value) => {
  if (!URL.canParse(value)) return false;
  const url = new URL(value);
  return !url.username && !url.password;
});

export const projectSummarySchema = z.strictObject({
  id: projectIdSchema,
  title: text(120),
  summary: text(400),
  href: destination.nullable().optional(),
});

export const projectListSchema = z.strictObject({
  locale: z.enum(["en", "es"]),
  projects: z.array(projectSummarySchema).max(50),
});

export const projectDetailSchema = projectSummarySchema.extend({
  detail: text(4000),
  technologies: z.array(text(64)).min(1).max(12),
});

export const projectTechnologiesSchema = z.strictObject({
  projectId: projectIdSchema,
  title: text(120),
  technologies: projectDetailSchema.shape.technologies,
});

export type ProjectSummary = z.infer<typeof projectSummarySchema>;
export type ProjectTechnologies = z.infer<typeof projectTechnologiesSchema>;
export type ProjectList = z.infer<typeof projectListSchema>;
export type ProjectDetail = z.infer<typeof projectDetailSchema>;
