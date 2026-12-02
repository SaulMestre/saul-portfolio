import { afterEach, describe, expect, it, vi } from "vitest";
import { loadPublicProjects } from "./public-projects";

const origin = "http://localhost:5080";
const project = { id: "sample", title: "Sample", summary: "Example project", href: null };

afterEach(() => vi.unstubAllGlobals());

describe("loadPublicProjects", () => {
  it("maps the validated server response and preserves an approved link", async () => {
    const fetcher = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({
        locale: "en",
        projects: [project, { ...project, id: "second", href: "https://example.com" }],
      }),
    });
    vi.stubGlobal("fetch", fetcher);
    expect(await loadPublicProjects("en", origin)).toEqual([
      { id: "sample", title: "Sample", description: "Example project", href: undefined },
      {
        id: "second",
        title: "Sample",
        description: "Example project",
        href: "https://example.com",
      },
    ]);
    expect(fetcher.mock.calls[0][0].href).toBe(`${origin}/api/portfolio/projects?locale=en`);
    expect(fetcher.mock.calls[0][1]).toMatchObject({ cache: "no-store", redirect: "error" });
  });

  it("preserves a successful empty catalog", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({ ok: true, json: async () => ({ locale: "es", projects: [] }) }),
    );
    expect(await loadPublicProjects("es", origin)).toEqual([]);
  });

  it.each([
    undefined,
    "invalid",
    "file:///tmp/test",
    "https://user@example.com",
    "https://:secret@example.com",
  ])("does not request invalid configuration %s", async (baseUrl) => {
    const fetcher = vi.fn();
    vi.stubGlobal("fetch", fetcher);
    expect(await loadPublicProjects("en", baseUrl)).toBeNull();
    expect(fetcher).not.toHaveBeenCalled();
  });

  it.each([
    { ok: false },
    { ok: true, json: async () => ({ locale: "es", projects: [] }) },
    {
      ok: true,
      json: async () => ({ locale: "en", projects: [{ ...project, href: "javascript:alert(1)" }] }),
    },
    {
      ok: true,
      json: async () => {
        throw new Error("Invalid JSON");
      },
    },
  ])("rejects unsuccessful or malformed responses", async (response) => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(response));
    expect(await loadPublicProjects("en", origin)).toBeNull();
  });

  it("handles network errors without inventing projects", async () => {
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new Error("Offline")));
    expect(await loadPublicProjects("en", origin)).toBeNull();
  });
});
