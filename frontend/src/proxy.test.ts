// @vitest-environment node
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
    expect(config.matcher).toEqual(["/", "/:locale/admin/:path*"]);
  });
});
