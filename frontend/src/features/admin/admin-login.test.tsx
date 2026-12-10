import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { AdminLogin } from "./admin-login";

describe("Admin login", () => {
  afterEach(() => {
    cleanup();
  });

  it.each([
    ["es", "Continuar con GitHub"],
    ["en", "Continue with GitHub"],
  ] as const)("shows the localized GitHub sign-in action in %s", (locale, label) => {
    render(
      <AdminLogin
        locale={locale}
        authStartUrl={`http://127.0.0.1:5080/api/admin/auth/github?locale=${locale}`}
      />,
    );

    expect(screen.getByRole("link", { name: label }).getAttribute("href")).toBe(
      `http://127.0.0.1:5080/api/admin/auth/github?locale=${locale}`,
    );
    expect(screen.queryByRole("textbox")).toBeNull();
    expect(screen.queryByRole("link", { name: /inicio|home/i })).toBeNull();
  });

  it.each([
    ["es", "unavailable", "El acceso de administración no está disponible."],
    ["en", "unavailable", "Administration is not available."],
    ["es", "denied", "No se pudo verificar el acceso del administrador."],
    ["en", "denied", "Administrator access could not be verified."],
    ["es", "expired", "La sesión ha caducado. Inicia sesión de nuevo."],
    ["en", "expired", "Your session has expired. Sign in again."],
  ] as const)("shows the %s %s state without offering credentials", (locale, error, message) => {
    render(<AdminLogin locale={locale} authStartUrl={null} error={error} />);

    expect(screen.getByRole("status").textContent).toContain(message);
    expect(screen.queryByRole("link", { name: /github/i })).toBeNull();
    expect(screen.queryByRole("textbox")).toBeNull();
  });
});
