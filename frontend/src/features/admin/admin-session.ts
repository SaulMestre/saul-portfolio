import { z } from "zod";

export const adminSessionSchema = z
  .object({
    authenticated: z.literal(true),
    displayName: z.string().min(1).max(100),
    requestToken: z.string().min(1),
  })
  .strict();

export type AdminSession = z.infer<typeof adminSessionSchema>;
