import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { PortfolioShell } from "./portfolio-shell";

afterEach(cleanup);

describe("PortfolioShell", () => {
  it.each([
    ["es", "Pregúntame", "Proyectos destacados"],
    ["en", "Ask me", "Featured projects"],
  ] as const)("renders the %s home in conversational-first order", (locale, title, projects) => {
    render(<PortfolioShell locale={locale} projects={null} />);
    const heading = screen.getByRole("heading", { level: 1, name: title });
    const field = screen.getByRole("textbox");
    const featured = screen.getByRole("heading", { level: 2, name: projects });
    expect(heading.compareDocumentPosition(field) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(field.compareDocumentPosition(featured) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.queryByRole("main")).toBeNull();
    expect(screen.queryByRole("link")).toBeNull();
  });
});
