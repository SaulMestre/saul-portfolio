import { afterEach, describe, expect, it, vi } from "vitest";
import { isAllowedAdminProxyRequest, proxyAdminRequest } from "./admin-proxy";

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

describe("Admin proxy", () => {
  it("allows only fixed administration routes and methods", () => {
    expect(isAllowedAdminProxyRequest("GET", "/api/admin/auth/session")).toBe(true);
    expect(isAllowedAdminProxyRequest("POST", "/api/admin/auth/mfa/verify")).toBe(true);
    expect(
      isAllowedAdminProxyRequest(
        "POST",
        "/api/admin/knowledge/documents/a7fd73f0-98d9-4ad9-9ab6-f57909af051e/retract",
      ),
    ).toBe(true);
    const documentPath = "/api/admin/knowledge/documents/a7fd73f0-98d9-4ad9-9ab6-f57909af051e";
    const revisionPath = `${documentPath}/revisions/ccbd7447-b62a-48e7-9e12-92319df20c41`;
    expect(isAllowedAdminProxyRequest("GET", revisionPath)).toBe(true);
    expect(isAllowedAdminProxyRequest("POST", revisionPath)).toBe(false);
    expect(isAllowedAdminProxyRequest("GET", `${revisionPath}/publish`)).toBe(false);
    expect(isAllowedAdminProxyRequest("POST", `${revisionPath}/reindex`)).toBe(true);
    expect(isAllowedAdminProxyRequest("GET", `${documentPath}/retract`)).toBe(false);
    expect(
      isAllowedAdminProxyRequest(
        "POST",
        "/api/admin/knowledge/documents/------------------------------------/retract",
      ),
    ).toBe(false);
    expect(isAllowedAdminProxyRequest("DELETE", "/api/admin/knowledge/documents")).toBe(false);
    expect(isAllowedAdminProxyRequest("GET", "/api/admin/https://attacker.example")).toBe(false);
    expect(isAllowedAdminProxyRequest("GET", "/api/portfolio/projects")).toBe(false);
  });

  it("uses the fixed backend and replaces caller proxy headers", async () => {
    vi.stubEnv("PORTFOLIO_ADMIN_BACKEND_URL", "http://127.0.0.1:5080");
    vi.stubEnv("PORTFOLIO_ADMIN_ORIGIN", "https://portfolio.example");
    vi.stubEnv("PORTFOLIO_ADMIN_PROXY_SECRET", "s".repeat(32));
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ authenticated: true }), {
        status: 200,
        headers: { "Content-Type": "application/json", "Set-Cookie": "safe=value; HttpOnly" },
      }),
    );
    vi.stubGlobal("fetch", fetchMock);

    const response = await proxyAdminRequest(
      new Request("https://portfolio.example/api/admin/auth/session?ignored=false", {
        headers: {
          cookie: "portfolio.admin.session=opaque",
          "x-portfolio-admin-proxy": "attacker",
        },
      }),
      "/api/admin/auth/session",
    );

    expect(response.status).toBe(200);
    const [destination, init] = fetchMock.mock.calls[0] as [URL, RequestInit];
    expect(destination.toString()).toBe(
      "http://127.0.0.1:5080/api/admin/auth/session?ignored=false",
    );
    const headers = init.headers as Headers;
    expect(headers.get("x-portfolio-admin-proxy")).toBe("s".repeat(32));
    expect(headers.get("x-portfolio-external-origin")).toBe("https://portfolio.example");
    expect(headers.get("cookie")).toBe("portfolio.admin.session=opaque");
    expect(response.headers.get("cache-control")).toBe("no-store");
  });

  it("fails closed for missing configuration and oversized bodies", async () => {
    const unavailable = await proxyAdminRequest(
      new Request("https://portfolio.example/api/admin/auth/session"),
      "/api/admin/auth/session",
    );
    expect(unavailable.status).toBe(503);

    vi.stubEnv("PORTFOLIO_ADMIN_BACKEND_URL", "http://127.0.0.1:5080");
    vi.stubEnv("PORTFOLIO_ADMIN_ORIGIN", "https://portfolio.example");
    vi.stubEnv("PORTFOLIO_ADMIN_PROXY_SECRET", "s".repeat(32));
    const oversized = await proxyAdminRequest(
      new Request("https://portfolio.example/api/admin/auth/mfa/verify", {
        method: "POST",
        headers: { "content-length": String(400 * 1024) },
        body: "{}",
      }),
      "/api/admin/auth/mfa/verify",
    );
    expect(oversized.status).toBe(413);
  });
});
