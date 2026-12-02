import { describe, expect, it } from "vitest";
import { projectDetailSchema, projectListSchema } from "./project-contract";

const summary = { id: "sample", title: "Sample", summary: "Summary" };

describe("public project schemas", () => {
  it("accepts bounded public list and detail results", () => {
    expect(projectListSchema.safeParse({ locale: "es", projects: [summary] }).success).toBe(true);
    expect(
      projectDetailSchema.safeParse({
        ...summary,
        href: "https://example.com/",
        detail: "Details",
        technologies: ["React"],
      }).success,
    ).toBe(true);
  });

  it.each(["http://example.com/", "javascript:void(0)", "not-a-url", "https://user@example.com/"])(
    "rejects unsafe destinations: %s",
    (href) => {
      expect(
        projectListSchema.safeParse({ locale: "en", projects: [{ ...summary, href }] }).success,
      ).toBe(false);
    },
  );

  it("rejects unexpected fields and unknown locales", () => {
    expect(projectListSchema.safeParse({ locale: "fr", projects: [] }).success).toBe(false);
    expect(
      projectListSchema.safeParse({ locale: "en", projects: [{ ...summary, published: false }] })
        .success,
    ).toBe(false);
  });
});
