import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import LocaleLayout, { generateMetadata, generateStaticParams } from "./layout";
import HomePage from "./page";

afterEach(() => {
  cleanup();
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

const params = (locale: string) => Promise.resolve({ locale });

describe("Localized routes", () => {
  it("generates both supported routes", () => {
    expect(generateStaticParams()).toEqual([{ locale: "es" }, { locale: "en" }]);
  });

  it.each([
    ["es", "Portfolio en desarrollo"],
    ["en", "Portfolio in development"],
  ])("keeps %s metadata private until launch", async (locale, title) => {
    const metadata = await generateMetadata({ params: params(locale) });
    expect(metadata.title).toBe(title);
    expect(metadata.description).toBeTruthy();
    expect(metadata.robots).toEqual({ index: false, follow: false });
    expect(metadata.icons).toEqual({ icon: "/portfolio-icon.svg" });
  });

  it.each(["es", "en"])("sets the document language to %s", async (locale) => {
    const layout = await LocaleLayout({
      children: <main>Content</main>,
      params: params(locale),
    });
    expect(layout.type).toBe("html");
    expect(layout.props.lang).toBe(locale);
  });

  it.each([
    ["es", "Hola, soy Saül. Construyo ideas."],
    ["en", "Hi, I’m Saül. I build ideas."],
  ])("renders the %s home page", async (locale, title) => {
    render(await HomePage({ params: params(locale) }));
    expect(screen.getByRole("heading", { level: 1 }).textContent).toBe(title);
  });

  it("renders the public API project rather than a hardcoded catalog", async () => {
    vi.stubEnv("PORTFOLIO_API_URL", "http://localhost:5080");
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({
          locale: "en",
          projects: [{ id: "sample", title: "Sample project", summary: "Approved example" }],
        }),
      }),
    );
    render(await HomePage({ params: params("en") }));
    expect(screen.getByRole("heading", { name: "Sample project" })).toBeTruthy();
    expect(screen.getByText("Approved example")).toBeTruthy();
  });

  it("rejects unsupported locales in metadata, layout and page", async () => {
    const invalid = params("fr");
    const notFoundError = "NEXT_HTTP_ERROR_FALLBACK;404";
    await expect(generateMetadata({ params: invalid })).rejects.toThrow(notFoundError);
    await expect(LocaleLayout({ children: null, params: invalid })).rejects.toThrow(notFoundError);
    await expect(HomePage({ params: invalid })).rejects.toThrow(notFoundError);
  });
});
