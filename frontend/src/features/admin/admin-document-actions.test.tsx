import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { mockPush, mockReplace, mockRefresh, mockSession } = vi.hoisted(() => ({
  mockPush: vi.fn(),
  mockReplace: vi.fn(),
  mockRefresh: vi.fn(),
  mockSession: {
    apiBaseUrl: "http://127.0.0.1:5080",
    locale: "en" as "en" | "es",
    requestToken: "synthetic-csrf-token" as string | null,
  },
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: mockPush, refresh: mockRefresh, replace: mockReplace }),
}));

vi.mock("./admin-session-context", () => ({
  useAdminSession: () => mockSession,
}));

import { AdminDocumentActions } from "./admin-document-actions";

const mockFetch = vi.fn<typeof fetch>();
const documentId = "a7fd73f0-98d9-4ad9-9ab6-f57909af051e";
const revisionId = "98c61a1c-c78d-4262-95cd-5cab839b28d3";

beforeEach(() => {
  mockSession.locale = "en";
  mockSession.requestToken = "synthetic-csrf-token";
  mockPush.mockReset();
  mockRefresh.mockReset();
  mockReplace.mockReset();
  mockFetch.mockReset();
  vi.stubGlobal("fetch", mockFetch);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function renderActions({
  approvedAt = null,
  isPublished = false,
}: {
  approvedAt?: string | null;
  isPublished?: boolean;
} = {}) {
  return render(
    <AdminDocumentActions
      approvedAt={approvedAt}
      documentId={documentId}
      isPublished={isPublished}
      onRevisionChanged={mockRefresh}
      revisionId={revisionId}
    />,
  );
}

function confirmAction(label: string) {
  fireEvent.click(screen.getByRole("button", { name: label }));
  return screen.getByRole("alertdialog");
}

describe("AdminDocumentActions", () => {
  it.each([
    ["en", "Upload new version", "Reindex document"],
    ["es", "Subir nueva versión", "Reindexar documento"],
  ] as const)("links to a new version of the same document (%s)", (locale, upload, reindex) => {
    mockSession.locale = locale;
    renderActions({ approvedAt: "2026-12-07T13:00:00Z", isPublished: true });

    expect(screen.getByRole("link", { name: upload }).getAttribute("href")).toBe(
      `/${locale}/admin/documents/new?documentId=${documentId}`,
    );
    expect(screen.getByRole("button", { name: reindex })).toBeTruthy();
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("moves focus into confirmation and restores it when cancelled with Escape", () => {
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });
    const trigger = screen.getByRole("button", { name: "Publish revision" });

    fireEvent.click(trigger);

    const dialog = screen.getByRole("alertdialog");
    const cancelButton = screen.getByRole("button", { name: "Cancel" });
    expect(document.activeElement).toBe(cancelButton);
    fireEvent.keyDown(dialog, { key: "Tab", shiftKey: true });
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Confirm publish" }));
    fireEvent.keyDown(dialog, { key: "Tab" });
    expect(document.activeElement).toBe(cancelButton);
    fireEvent.keyDown(dialog, { key: "Escape" });

    expect(screen.queryByRole("alertdialog")).toBeNull();
    expect(document.activeElement).toBe(trigger);
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("requires confirmation and sends one protected publish request", async () => {
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(JSON.stringify({ code: "published", documentId, revisionId }), {
          status: 200,
        }),
      ),
    );
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });

    confirmAction("Publish revision");
    expect(mockFetch).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Confirm publish" }));

    await waitFor(() => {
      expect(mockFetch).toHaveBeenCalledOnce();
      expect(mockRefresh).toHaveBeenCalledOnce();
    });
    const [url, options] = mockFetch.mock.calls[0];
    expect(String(url)).toBe(
      `http://127.0.0.1:5080/api/admin/knowledge/documents/${documentId}/revisions/${revisionId}/publish`,
    );
    expect(options).toMatchObject({
      method: "POST",
      credentials: "include",
      cache: "no-store",
      headers: {
        "X-CSRF-TOKEN": "synthetic-csrf-token",
        "Idempotency-Key": expect.any(String),
      },
    });
    expect((await screen.findByRole("status")).textContent).toContain("Revision published.");
  });

  it.each([
    ["approval_rejected", "The revision could not be approved."],
    ["indexing_rejected", "The revision could not be indexed."],
    ["publication_rejected", "The revision could not be published."],
    ["project_id_conflict", "A published project already uses this project identifier."],
    ["operation_conflict", "The document changed. Refresh and try again."],
    ["revision_not_approved", "Approve the revision before staging another one."],
    ["revision_not_found", "This revision was not found."],
    ["document_not_found", "This document was not found."],
    ["operation_in_progress", "The operation is still in progress. Wait before retrying."],
    ["admin_unavailable", "The document service is unavailable."],
    ["admin_configuration_incomplete", "The document service is unavailable."],
    ["unexpected_outcome", "The operation could not be completed."],
  ])("shows the specific %s result", async (code, expected) => {
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(JSON.stringify({ code }), {
          status: 409,
          headers: { "Content-Type": "application/problem+json" },
        }),
      ),
    );
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });
    confirmAction("Publish revision");
    fireEvent.click(screen.getByRole("button", { name: "Confirm publish" }));

    expect((await screen.findByRole("alert")).textContent).toContain(expected);
    expect(mockRefresh).not.toHaveBeenCalled();
  });

  it("stages reindexing as a draft without publishing it", async () => {
    const replacementId = "35fe49f9-9704-4691-9674-16df9319adce";
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(
          JSON.stringify({ code: "reindex_staged", documentId, revisionId: replacementId }),
          {
            status: 201,
          },
        ),
      ),
    );
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });

    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));

    expect((await screen.findByRole("status")).textContent).toContain(
      "A new draft is ready. The current published revision remains active until you publish the draft.",
    );
    expect(screen.getByRole("link", { name: "Review staged draft" }).getAttribute("href")).toBe(
      `/en/admin/documents/${documentId}/revisions/${replacementId}`,
    );
    expect(mockFetch).toHaveBeenCalledOnce();
    expect(
      (screen.getByRole("button", { name: "Reindex document" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(mockRefresh).not.toHaveBeenCalled();
  });

  it("retracts only after explicit confirmation", async () => {
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(JSON.stringify({ code: "retracted", documentId }), { status: 200 }),
      ),
    );
    renderActions({
      approvedAt: "2026-12-07T13:00:00Z",
      isPublished: true,
    });

    confirmAction("Retract document");
    expect(mockFetch).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Confirm retraction" }));

    expect((await screen.findByRole("status")).textContent).toContain("Document retracted.");
    expect(mockFetch).toHaveBeenCalledOnce();
    expect(String(mockFetch.mock.calls[0][0])).toBe(
      `http://127.0.0.1:5080/api/admin/knowledge/documents/${documentId}/retract`,
    );
    expect(mockRefresh).toHaveBeenCalledOnce();
  });

  it("uses localized success copy", async () => {
    mockSession.locale = "es";
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(JSON.stringify({ code: "published", documentId, revisionId }), {
          status: 200,
        }),
      ),
    );
    renderActions();
    confirmAction("Publicar revisión");
    fireEvent.click(screen.getByRole("button", { name: "Confirmar publicación" }));

    expect((await screen.findByRole("status")).textContent).toContain("Revisión publicada.");
  });

  it("redirects to sign-in when the session expires during an action", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 401 }));
    renderActions({ approvedAt: "2026-12-07T13:00:00Z", isPublished: true });
    confirmAction("Retract document");
    fireEvent.click(screen.getByRole("button", { name: "Confirm retraction" }));

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith("/en/admin/login?error=expired");
    });
    expect(mockRefresh).not.toHaveBeenCalled();
  });

  it("shows a safe error for malformed success responses and network failures", async () => {
    mockFetch.mockResolvedValue(new Response("{", { status: 200 }));
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The operation could not be completed.",
    );

    mockFetch.mockRejectedValue(new TypeError("synthetic network failure"));
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toContain(
        "The document service is unavailable.",
      ),
    );
  });

  it("uses the failure message for malformed errors and unknown outcome codes", async () => {
    mockFetch.mockResolvedValue(new Response("{", { status: 409 }));
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The operation could not be completed.",
    );

    mockFetch.mockResolvedValue(
      new Response(JSON.stringify({ code: "unexpected_outcome" }), { status: 409 }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The operation could not be completed.",
    );
  });

  it("rejects incomplete or mismatched successful lifecycle responses", async () => {
    const stagedRevisionId = "35fe49f9-9704-4691-9674-16df9319adce";
    mockFetch.mockResolvedValueOnce(
      new Response(JSON.stringify({ code: "reindex_staged", documentId }), { status: 201 }),
    );
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The document service is unavailable.",
    );

    mockFetch.mockResolvedValueOnce(
      new Response(
        JSON.stringify({ code: "reindex_staged", documentId, revisionId: stagedRevisionId }),
        { status: 201 },
      ),
    );
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    await screen.findByRole("status");
    const firstKey = new Headers(mockFetch.mock.calls[0][1]?.headers).get("Idempotency-Key");
    const retryKey = new Headers(mockFetch.mock.calls[1][1]?.headers).get("Idempotency-Key");
    expect(retryKey).toBe(firstKey);

    mockFetch.mockResolvedValueOnce(
      new Response(
        JSON.stringify({
          code: "published",
          documentId: "35fe49f9-9704-4691-9674-16df9319adce",
          revisionId,
        }),
        { status: 200 },
      ),
    );
    confirmAction("Publish revision");
    fireEvent.click(screen.getByRole("button", { name: "Confirm publish" }));
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The document service is unavailable.",
    );
    expect(mockRefresh).not.toHaveBeenCalled();
  });

  it("requires a session token before enabling lifecycle actions", () => {
    mockSession.requestToken = null;
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });

    expect(
      (screen.getByRole("button", { name: "Publish revision" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Reindex document" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("keeps the same idempotency key when retrying an unchanged operation", async () => {
    mockFetch.mockResolvedValueOnce(
      new Response(JSON.stringify({ code: "operation_in_progress" }), { status: 409 }),
    );
    mockFetch.mockResolvedValueOnce(
      new Response(
        JSON.stringify({
          code: "reindex_staged",
          documentId,
          revisionId: "35fe49f9-9704-4691-9674-16df9319adce",
        }),
        { status: 201 },
      ),
    );
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });

    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    await screen.findByRole("alert");
    fireEvent.click(screen.getByRole("button", { name: "Reindex document" }));
    await screen.findByRole("status");

    const firstOptions = mockFetch.mock.calls[0][1];
    const secondOptions = mockFetch.mock.calls[1][1];
    const firstKey = new Headers(firstOptions?.headers).get("Idempotency-Key");
    const secondKey = new Headers(secondOptions?.headers).get("Idempotency-Key");
    expect(firstKey).toMatch(/^[0-9a-f-]{36}$/i);
    expect(secondKey).toBe(firstKey);
  });

  it("prevents duplicate submissions while an operation is pending", async () => {
    let resolveRequest!: (response: Response) => void;
    mockFetch.mockReturnValue(
      new Promise<Response>((resolve) => {
        resolveRequest = resolve;
      }),
    );
    renderActions({ approvedAt: "2026-12-07T13:00:00Z" });
    confirmAction("Publish revision");
    const confirmButton = screen.getByRole("button", { name: "Confirm publish" });

    fireEvent.click(confirmButton);
    fireEvent.click(confirmButton);

    expect(mockFetch).toHaveBeenCalledOnce();
    expect(
      (screen.getByRole("button", { name: "Publishing revision…" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    resolveRequest(
      new Response(JSON.stringify({ code: "published", documentId, revisionId }), { status: 200 }),
    );
    await waitFor(() => expect(mockRefresh).toHaveBeenCalledOnce());
  });

  it("offers publication for a draft but keeps reindex and retract state-gated", () => {
    renderActions();

    expect(screen.queryByRole("button", { name: "Publish revision" })).not.toBeNull();
    expect(screen.queryByRole("button", { name: "Reindex document" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Retract document" })).toBeNull();
  });
});
