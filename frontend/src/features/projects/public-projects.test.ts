import { afterEach, describe, expect, it, vi } from "vitest";
import { loadPublicProject, loadPublicProjects } from "./public-projects";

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

describe("loadPublicProject", () => {
  const detail = { ...project, detail: "Detail", technologies: ["React"] };

  it("reads one current publication for the requested locale", async () => {
    const fetcher = vi.fn().mockResolvedValue(Response.json(detail));
    vi.stubGlobal("fetch", fetcher);
    expect(await loadPublicProject("sample", "es", origin)).toEqual({
      status: "found",
      project: detail,
    });
    expect(fetcher.mock.calls[0][0].href).toBe(`${origin}/api/portfolio/projects/sample?locale=es`);
    expect(fetcher.mock.calls[0][1]).toMatchObject({ cache: "no-store", redirect: "error" });
  });

  it.each([
    ["a withdrawn project", new Response(null, { status: 404 }), "not_found"],
    ["a server failure", new Response(null, { status: 500 }), "unavailable"],
    ["another project", Response.json({ ...detail, id: "other" }), "unavailable"],
    ["an unsafe link", Response.json({ ...detail, href: "javascript:alert(1)" }), "unavailable"],
    ["invalid JSON", new Response("<html>"), "unavailable"],
  ])("reports %s safely", async (_name, response, status) => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(response));
    expect(await loadPublicProject("sample", "en", origin)).toEqual({ status });
  });

  it("does not request without a valid origin", async () => {
    const fetcher = vi.fn();
    vi.stubGlobal("fetch", fetcher);
    expect(await loadPublicProject("sample", "en", undefined)).toEqual({ status: "unavailable" });
    expect(fetcher).not.toHaveBeenCalled();
  });
});
