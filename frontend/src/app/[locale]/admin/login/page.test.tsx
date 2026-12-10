import { afterEach, describe, expect, it, vi } from "vitest";

const mockNotFound = vi.hoisted(() =>
  vi.fn(() => {
    throw new Error("not-found");
  }),
);
vi.mock("next/navigation", () => ({ notFound: mockNotFound }));

import AdminLoginPage from "./page";

afterEach(() => {
  vi.unstubAllEnvs();
});

describe("Admin login route", () => {
  it("builds a localized backend OAuth start URL from the API origin", async () => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080/base?ignored=yes#ignored");
    const page = await AdminLoginPage({
      params: Promise.resolve({ locale: "en" }),
      searchParams: Promise.resolve({}),
    });

    expect(page.props.authStartUrl).toBe("http://127.0.0.1:5080/api/admin/auth/github?locale=en");
    expect(page.props.error).toBeUndefined();
  });

  it.each(["", "javascript:alert(1)", "http://user:pass@127.0.0.1:5080", "not a url"])(
    "does not create an OAuth URL from invalid API configuration: %s",
    async (apiBaseUrl) => {
      vi.stubEnv("PORTFOLIO_API_URL", apiBaseUrl);
      const page = await AdminLoginPage({
        params: Promise.resolve({ locale: "es" }),
        searchParams: Promise.resolve({}),
      });

      expect(page.props.authStartUrl).toBeNull();
    },
  );

  it("maps only recognized callback errors and selects the first query value", async () => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://127.0.0.1:5080");
    const page = await AdminLoginPage({
      params: Promise.resolve({ locale: "es" }),
      searchParams: Promise.resolve({ error: ["expired", "denied"] }),
    });
    const unknownError = await AdminLoginPage({
      params: Promise.resolve({ locale: "es" }),
      searchParams: Promise.resolve({ error: "provider-details" }),
    });

    expect(page.props.error).toBe("expired");
    expect(unknownError.props.error).toBe("provider-details");
  });

  it("rejects unsupported locales", async () => {
    await expect(
      AdminLoginPage({
        params: Promise.resolve({ locale: "fr" }),
        searchParams: Promise.resolve({}),
      }),
    ).rejects.toThrow("not-found");
    expect(mockNotFound).toHaveBeenCalled();
  });
});
