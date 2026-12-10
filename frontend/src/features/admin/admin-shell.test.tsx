import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AdminShell } from "./admin-shell";

const mockRouter = vi.hoisted(() => ({ replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => mockRouter }));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

beforeEach(() => {
  mockRouter.replace.mockReset();
});

const apiBaseUrl = "http://127.0.0.1:5080";

function sessionResponse(status = 200, requestToken = "synthetic-csrf-token") {
  return {
    ok: status === 200,
    status,
    json: async () => ({
      authenticated: true,
      displayName: "synthetic-owner",
      requestToken,
    }),
  };
}

describe("Admin shell", () => {
  it("loads an antiforgery token and renders the private content without public navigation", async () => {
    const fetchMock = vi.fn().mockResolvedValue(sessionResponse());
    vi.stubGlobal("fetch", fetchMock);
    render(
      <AdminShell locale="en" displayName="synthetic-owner" apiBaseUrl={apiBaseUrl}>
        <p>Private content</p>
      </AdminShell>,
    );

    expect(screen.getByRole("heading", { name: "Private administration" })).toBeTruthy();
    expect(screen.getByText("Private content")).toBeTruthy();
    expect(screen.queryByRole("link", { name: /home|inicio/i })).toBeNull();
    await waitFor(() =>
      expect(screen.getByRole("button", { name: "Sign out" }).hasAttribute("disabled")).toBe(false),
    );
    expect(fetchMock).toHaveBeenCalledWith(new URL("/api/admin/auth/session", apiBaseUrl), {
      cache: "no-store",
      credentials: "include",
    });
  });

  it.each([401, 403])("redirects an expired or forbidden session (%s)", async (status) => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(sessionResponse(status)));
    render(<AdminShell locale="es" displayName="owner" apiBaseUrl={apiBaseUrl} />);

    await waitFor(() =>
      expect(mockRouter.replace).toHaveBeenCalledWith("/es/admin/login?error=expired"),
    );
  });

  it("shows a localized unavailable state when the session endpoint is unavailable", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(sessionResponse(503)));
    render(<AdminShell locale="es" displayName="owner" apiBaseUrl={apiBaseUrl} />);

    expect(
      await screen.findByText("El servicio de administración no está disponible."),
    ).toBeTruthy();
  });

  it("shows an unavailable state for a malformed session response", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        status: 200,
        json: async () => ({ authenticated: true, displayName: "owner", unexpected: true }),
      }),
    );
    render(<AdminShell locale="en" displayName="owner" apiBaseUrl={apiBaseUrl} />);

    expect(await screen.findByText("The administration service is not available.")).toBeTruthy();
  });

  it("shows an unavailable state when the session request cannot connect", async () => {
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("network unavailable")));
    render(<AdminShell locale="en" displayName="owner" apiBaseUrl={apiBaseUrl} />);

    expect(await screen.findByText("The administration service is not available.")).toBeTruthy();
  });

  it("posts the antiforgery token and redirects after a confirmed logout", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce(sessionResponse())
      .mockResolvedValueOnce({ ok: true, status: 204 });
    vi.stubGlobal("fetch", fetchMock);
    render(<AdminShell locale="en" displayName="owner" apiBaseUrl={apiBaseUrl} />);

    const button = await screen.findByRole("button", { name: "Sign out" });
    await waitFor(() => expect(button.hasAttribute("disabled")).toBe(false));
    fireEvent.click(button);

    await waitFor(() => expect(mockRouter.replace).toHaveBeenCalledWith("/en/admin/login"));
    expect(fetchMock).toHaveBeenNthCalledWith(2, new URL("/api/admin/auth/logout", apiBaseUrl), {
      method: "POST",
      credentials: "include",
      cache: "no-store",
      headers: { "X-CSRF-TOKEN": "synthetic-csrf-token" },
    });
  });

  it.each([401, 403])(
    "returns to sign-in if logout finds an expired session (%s)",
    async (status) => {
      vi.stubGlobal(
        "fetch",
        vi
          .fn()
          .mockResolvedValueOnce(sessionResponse())
          .mockResolvedValueOnce({ ok: false, status }),
      );
      render(<AdminShell locale="es" displayName="owner" apiBaseUrl={apiBaseUrl} />);
      const button = await screen.findByRole("button", { name: "Cerrar sesión" });
      await waitFor(() => expect(button.hasAttribute("disabled")).toBe(false));
      fireEvent.click(button);

      await waitFor(() =>
        expect(mockRouter.replace).toHaveBeenCalledWith("/es/admin/login?error=expired"),
      );
    },
  );

  it("shows a recoverable localized logout error for server and network failures", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce(sessionResponse())
      .mockResolvedValueOnce({ ok: false, status: 503 });
    vi.stubGlobal("fetch", fetchMock);
    render(<AdminShell locale="en" displayName="owner" apiBaseUrl={apiBaseUrl} />);
    const button = await screen.findByRole("button", { name: "Sign out" });
    await waitFor(() => expect(button.hasAttribute("disabled")).toBe(false));
    fireEvent.click(button);
    expect(await screen.findByText("Could not sign out. Please try again.")).toBeTruthy();

    fetchMock.mockRejectedValueOnce(new TypeError("network unavailable"));
    fireEvent.click(button);
    expect(await screen.findByText("Could not sign out. Please try again.")).toBeTruthy();
  });
});
