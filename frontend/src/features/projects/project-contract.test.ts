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

  it.each([
    ["a malformed identifier", { id: "Not A Slug" }],
    ["an oversized identifier", { id: "a".repeat(65) }],
    ["a blank title", { title: "   " }],
    ["an oversized title", { title: "a".repeat(121) }],
    ["an oversized summary", { summary: "a".repeat(401) }],
    ["an oversized detail", { detail: "a".repeat(4001) }],
    ["no technologies", { technologies: [] }],
    ["too many technologies", { technologies: Array.from({ length: 13 }, () => "React") }],
    ["an oversized technology", { technologies: ["a".repeat(65)] }],
    ["non-text technologies", { technologies: [{ name: "React" }] }],
    ["a credentialed destination", { href: "https://user:secret@example.com/" }],
    ["a data destination", { href: "data:text/html,unsafe" }],
  ])("rejects project details with %s", (_description, override) => {
    const detail = { ...summary, detail: "Details", technologies: ["React"] };
    expect(projectDetailSchema.safeParse(detail).success).toBe(true);
    expect(projectDetailSchema.safeParse({ ...detail, ...override }).success).toBe(false);
  });

  it("bounds the number of listed projects", () => {
    const list = (length: number) => ({
      locale: "en",
      projects: Array.from({ length }, (_, index) => ({ ...summary, id: `sample-${index}` })),
    });
    expect(projectListSchema.safeParse(list(50)).success).toBe(true);
    expect(projectListSchema.safeParse(list(51)).success).toBe(false);
  });

  it("rejects unexpected fields and unknown locales", () => {
    expect(projectListSchema.safeParse({ locale: "fr", projects: [] }).success).toBe(false);
    expect(
      projectListSchema.safeParse({ locale: "en", projects: [{ ...summary, published: false }] })
        .success,
    ).toBe(false);
  });
});
