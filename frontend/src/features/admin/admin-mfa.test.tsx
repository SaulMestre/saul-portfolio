import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AdminMfa } from "./admin-mfa";

const mockReplace = vi.hoisted(() => vi.fn());
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: mockReplace }) }));

afterEach(() => {
  cleanup();
  mockReplace.mockReset();
  vi.unstubAllGlobals();
});

describe("Admin MFA", () => {
  it.each([
    ["es", "Verificación en dos pasos", "Código de autenticación"],
    ["en", "Two-step verification", "Authentication code"],
  ] as const)("renders the accessible %s challenge", async (locale, heading, label) => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        status: 200,
        json: async () => ({
          expiresAt: "2026-12-10T18:05:00+00:00",
          requestToken: "synthetic-csrf",
        }),
      }),
    );

    render(<AdminMfa locale={locale} apiBaseUrl="http://127.0.0.1:5080" />);

    expect(screen.getByRole("heading", { name: heading })).toBeTruthy();
    const input = screen.getByLabelText(label);
    expect(input.getAttribute("inputmode")).toBe("numeric");
    expect(input.getAttribute("autocomplete")).toBe("one-time-code");
    await waitFor(() => expect(input.hasAttribute("disabled")).toBe(false));
  });

  it("preserves a leading zero and submits only after explicit confirmation", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => ({
          expiresAt: "2026-12-10T18:05:00+00:00",
          requestToken: "synthetic-csrf",
        }),
      })
      .mockResolvedValueOnce({ ok: true, status: 204 });
    vi.stubGlobal("fetch", fetchMock);
    render(<AdminMfa locale="en" apiBaseUrl="http://127.0.0.1:5080" />);
    const input = screen.getByLabelText("Authentication code");
    await waitFor(() => expect(input.hasAttribute("disabled")).toBe(false));

    fireEvent.change(input, { target: { value: "012345" } });
    expect((input as HTMLInputElement).value).toBe("012345");
    expect(fetchMock).toHaveBeenCalledTimes(1);
    fireEvent.click(screen.getByRole("button", { name: "Verify code" }));

    await waitFor(() => expect(mockReplace).toHaveBeenCalledWith("/en/admin"));
    expect(fetchMock).toHaveBeenNthCalledWith(
      2,
      new URL("/api/admin/auth/mfa/verify", "http://127.0.0.1:5080"),
      expect.objectContaining({
        method: "POST",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": "synthetic-csrf" },
        body: JSON.stringify({ code: "012345" }),
      }),
    );
  });

  it.each([
    ["mfa_code_invalid", "That code is not valid."],
    ["mfa_code_reused", "already been used"],
    ["mfa_locked", "Too many attempts"],
  ])("maps %s without exposing backend details", async (errorCode, expectedText) => {
    vi.stubGlobal(
      "fetch",
      vi
        .fn()
        .mockResolvedValueOnce({
          ok: true,
          status: 200,
          json: async () => ({
            expiresAt: "2026-12-10T18:05:00+00:00",
            requestToken: "synthetic-csrf",
          }),
        })
        .mockResolvedValueOnce({
          ok: false,
          status: errorCode === "mfa_locked" ? 429 : 400,
          json: async () => ({ code: errorCode, provider: "must-not-render" }),
        }),
    );
    render(<AdminMfa locale="en" apiBaseUrl="http://127.0.0.1:5080" />);
    const input = screen.getByLabelText("Authentication code");
    await waitFor(() => expect(input.hasAttribute("disabled")).toBe(false));
    fireEvent.change(input, { target: { value: "123456" } });
    fireEvent.submit(input.closest("form")!);

    expect(await screen.findByText(new RegExp(expectedText))).toBeTruthy();
    expect(screen.queryByText("must-not-render")).toBeNull();
  });

  it("allows retry after an incorrect code without granting a session", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => ({
          expiresAt: "2026-12-10T18:05:00+00:00",
          requestToken: "synthetic-csrf",
        }),
      })
      .mockResolvedValueOnce({
        ok: false,
        status: 400,
        json: async () => ({ code: "mfa_code_invalid" }),
      })
      .mockResolvedValueOnce({ ok: true, status: 204 });
    vi.stubGlobal("fetch", fetchMock);
    render(<AdminMfa locale="en" apiBaseUrl="http://127.0.0.1:5080" />);
    const input = screen.getByLabelText("Authentication code");
    await waitFor(() => expect(input.hasAttribute("disabled")).toBe(false));

    fireEvent.change(input, { target: { value: "123456" } });
    fireEvent.submit(input.closest("form")!);
    expect(await screen.findByText(/That code is not valid/)).toBeTruthy();
    expect(mockReplace).not.toHaveBeenCalled();
    await waitFor(() => expect(input.hasAttribute("disabled")).toBe(false));

    fireEvent.change(input, { target: { value: "012345" } });
    fireEvent.submit(input.closest("form")!);
    await waitFor(() => expect(mockReplace).toHaveBeenCalledWith("/en/admin"));
    expect(fetchMock).toHaveBeenCalledTimes(3);
  });

  it("shows recovery guidance when the pending challenge is unavailable", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({ ok: false, status: 401, json: async () => ({}) }),
    );
    render(<AdminMfa locale="en" apiBaseUrl="http://127.0.0.1:5080" />);

    expect(await screen.findByText("Verification has expired. Sign in again.")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Return to sign in" }).getAttribute("href")).toBe(
      "/en/admin/login",
    );
    expect(screen.queryByText(/document/i)).toBeNull();
  });
});
