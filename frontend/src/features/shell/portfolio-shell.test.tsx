import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { PortfolioShell } from "./portfolio-shell";

afterEach(cleanup);

describe("PortfolioShell", () => {
  it.each([
    [
      "es",
      "Hola, soy Saül. Construyo ideas.",
      "Pregúntame",
      "Proyectos destacados",
      "Conecta con tu IA",
      "Mi historia",
    ],
    [
      "en",
      "Hi, I’m Saül. I build ideas.",
      "Ask me",
      "Featured projects",
      "Connect with your AI",
      "My story",
    ],
  ] as const)(
    "renders the %s home in conversational-first order",
    (locale, title, ask, projects, ai, story) => {
      render(<PortfolioShell locale={locale} projects={null} />);
      const heading = screen.getByRole("heading", { level: 1, name: title });
      const field = screen.getByRole("textbox");
      const featured = screen.getByRole("heading", { level: 2, name: projects });
      expect(
        heading.compareDocumentPosition(field) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
      expect(
        field.compareDocumentPosition(featured) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
      expect(screen.queryByRole("main")).toBeNull();
      expect(screen.getByRole("heading", { name: ask })).toBeTruthy();
      expect(screen.getByRole("link", { name: ask }).getAttribute("href")).toBe("#ask");
      expect(screen.getByRole("heading", { name: ai })).toBeTruthy();
      expect(screen.getByRole("heading", { name: story })).toBeTruthy();
      expect(screen.getAllByRole("link")).toHaveLength(2);
    },
  );
});
