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

  it.each(["/es/admin", "/en/admin/login", "/es/admin/mfa"])(
    "marks %s private and uncacheable",
    (path) => {
      const response = proxy(new NextRequest(`https://example.test${path}`));

      expect(response.headers.get("cache-control")).toBe("private, no-store");
      expect(response.headers.get("x-robots-tag")).toBe("noindex, nofollow");
    },
  );

  it("restricts the proxy to the root and supported admin locales", () => {
    expect(config.matcher).toEqual(["/", "/es/admin/:path*", "/en/admin/:path*"]);
  });
});
