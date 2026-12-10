import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { AdminUnavailable } from "./admin-unavailable";

afterEach(cleanup);

describe("Unavailable administration", () => {
  it.each([
    ["es", "El servicio de administración no está disponible.", "Reintentar"],
    ["en", "The administration service is not available.", "Try again"],
  ] as const)("shows a localized retry state in %s", (locale, message, retry) => {
    render(<AdminUnavailable locale={locale} />);

    expect(screen.getByRole("status").textContent).toBe(message);
    expect(screen.getByRole("link", { name: retry }).getAttribute("href")).toBe(`/${locale}/admin`);
  });
});
