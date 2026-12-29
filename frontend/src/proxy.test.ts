// @vitest-environment node
import { unstable_doesProxyMatch } from "next/experimental/testing/server";
import { NextRequest } from "next/server";
import { describe, expect, it } from "vitest";
import { config, proxy } from "./proxy";

describe("Request proxy", () => {
  it("redirects the root path to the Spanish home page", () => {
    const response = proxy(new NextRequest("https://example.test/"));
    expect(response.status).toBe(307);
    expect(response.headers.get("location")).toBe("https://example.test/es");
  });

  it("marks localized admin routes private and uncacheable", () => {
    const response = proxy(new NextRequest("https://example.test/es/admin/login"));

    expect(response.headers.get("cache-control")).toBe("private, no-store");
    expect(response.headers.get("x-robots-tag")).toBe("noindex, nofollow");
  });

  it("matches the root and localized admin routes", () => {
    expect(config.matcher).toEqual([
      "/",
      "/es/admin/:path*",
      "/en/admin/:path*",
    ]);
  });
  it.each(["/", "/es/admin", "/en/admin/login", "/es/admin/mfa"])(
    "matches %s",
    (url) => {
      expect(unstable_doesProxyMatch({ config, url })).toBe(true);
    },
  );

  it.each([
    "/api/admin/auth/github?locale=es",
    "/api/admin/session",
    "/signin-github",
    "/es",
  ])("does not intercept %s", (url) => {
    expect(unstable_doesProxyMatch({ config, url })).toBe(false);
  });
});
