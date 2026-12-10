import { afterEach, describe, expect, it, vi } from "vitest";

const mockHeaders = vi.hoisted(() => vi.fn());
const mockNotFound = vi.hoisted(() =>
  vi.fn(() => {
    throw new Error("not-found");
  }),
);
const mockRedirect = vi.hoisted(() =>
  vi.fn((path: string) => {
    throw new Error(`redirect:${path}`);
  }),
);
vi.mock("next/headers", () => ({ headers: mockHeaders }));
vi.mock("next/navigation", () => ({ notFound: mockNotFound, redirect: mockRedirect }));

import ProtectedAdminLayout from "./layout";
import { AdminShell } from "../../../../features/admin/admin-shell";
import { AdminUnavailable } from "../../../../features/admin/admin-unavailable";

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  mockHeaders.mockReset();
  mockNotFound.mockClear();
  mockRedirect.mockClear();
});

const children = <p>Protected document manager</p>;

describe("Protected admin layout", () => {
  it("forwards the browser cookie to the API without caching and renders the shell", async () => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080");
    mockHeaders.mockResolvedValue(new Headers({ cookie: "portfolio.admin.session=opaque" }));
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        authenticated: true,
        displayName: "synthetic-owner",
        requestToken: "synthetic-csrf-token",
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const layout = await ProtectedAdminLayout({
      children,
      params: Promise.resolve({ locale: "en" }),
    });

    expect(fetchMock).toHaveBeenCalledWith(
      new URL("/api/admin/auth/session", "http://127.0.0.1:5080"),
      {
        headers: { cookie: "portfolio.admin.session=opaque" },
        cache: "no-store",
        redirect: "manual",
      },
    );
    expect(layout.type).toBe(AdminShell);
    expect(layout.props.displayName).toBe("synthetic-owner");
    expect(layout.props.children).toBe(children);
  });

  it.each(["", "ftp://127.0.0.1:5080", "http://user:pass@127.0.0.1:5080"])(
    "shows unavailable for invalid API configuration: %s",
    async (apiBaseUrl) => {
      vi.stubEnv("PORTFOLIO_API_URL", apiBaseUrl);
      const layout = await ProtectedAdminLayout({
        children,
        params: Promise.resolve({ locale: "es" }),
      });

      expect(layout.type).toBe(AdminUnavailable);
    },
  );

  it("shows unavailable when the API cannot be reached", async () => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080");
    mockHeaders.mockResolvedValue(new Headers());
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("network unavailable")));

    const layout = await ProtectedAdminLayout({
      children,
      params: Promise.resolve({ locale: "es" }),
    });

    expect(layout.type).toBe(AdminUnavailable);
  });

  it.each([
    [401, "/es/admin/login?error=expired"],
    [403, "/es/admin/login?error=denied"],
  ])("redirects unauthorized sessions (%s)", async (status, target) => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080");
    mockHeaders.mockResolvedValue(new Headers());
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status }));

    await expect(
      ProtectedAdminLayout({ children, params: Promise.resolve({ locale: "es" }) }),
    ).rejects.toThrow(`redirect:${target}`);
  });

  it.each([
    { status: 503, body: {} },
    { status: 200, body: null },
    {
      status: 200,
      body: { authenticated: true, displayName: "owner", requestToken: "token", extra: true },
    },
  ])(
    "shows unavailable for an unavailable or malformed session response",
    async ({ status, body }) => {
      vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080");
      mockHeaders.mockResolvedValue(new Headers());
      vi.stubGlobal(
        "fetch",
        vi.fn().mockResolvedValue({
          ok: status === 200,
          status,
          json: async () => body,
        }),
      );

      const layout = await ProtectedAdminLayout({
        children,
        params: Promise.resolve({ locale: "en" }),
      });

      expect(layout.type).toBe(AdminUnavailable);
    },
  );

  it("shows unavailable when the session response is not valid JSON", async () => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080");
    mockHeaders.mockResolvedValue(new Headers());
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        status: 200,
        json: async () => {
          throw new SyntaxError("invalid json");
        },
      }),
    );

    const layout = await ProtectedAdminLayout({
      children,
      params: Promise.resolve({ locale: "en" }),
    });

    expect(layout.type).toBe(AdminUnavailable);
  });

  it("rejects unsupported locales", async () => {
    await expect(
      ProtectedAdminLayout({ children, params: Promise.resolve({ locale: "fr" }) }),
    ).rejects.toThrow("not-found");
  });
});
