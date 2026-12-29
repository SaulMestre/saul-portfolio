import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { GET } from "./[projectId]/route";

const detail = { id: "alpha", title: "Alpha", summary: "S", detail: "D", technologies: ["React"] };

function get(id: string, query = "?locale=en") {
  return GET(new Request(`https://portfolio.example.test/api/projects/${id}${query}`), {
    params: Promise.resolve({ projectId: id }),
  });
}

beforeEach(() => vi.stubEnv("PORTFOLIO_API_URL", "https://backend.internal.test"));
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

describe("project detail route", () => {
  it("returns only the validated published project without caching", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(Response.json(detail)));
    const response = await get("alpha");
    expect(await response.json()).toEqual(detail);
    expect(response.headers.get("cache-control")).toBe("no-store");
  });

  it.each([
    ["../admin", "?locale=en"],
    ["Alpha", "?locale=en"],
    ["alpha", "?locale=fr"],
    ["alpha", ""],
  ])("rejects %s%s without calling the backend", async (id, query) => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    expect((await get(id, query)).status).toBe(400);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    [404, 404, "project.not_found"],
    [500, 503, "project.unavailable"],
  ])("maps backend %i to a safe %i", async (upstream, status, code) => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("secret", { status: upstream })));
    const response = await get("alpha");
    expect(response.status).toBe(status);
    expect(await response.json()).toEqual({ type: code, title: code, status, code });
  });
});
