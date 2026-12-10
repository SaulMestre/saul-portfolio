import { cleanup, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { mockRouter, mockSession } = vi.hoisted(() => ({
  mockRouter: { replace: vi.fn() },
  mockSession: {
    apiBaseUrl: "http://127.0.0.1:5080",
    locale: "en" as "en" | "es",
    requestToken: "synthetic-csrf-token" as string | null,
  },
}));

vi.mock("next/navigation", () => ({ useRouter: () => mockRouter }));
vi.mock("./admin-session-context", () => ({ useAdminSession: () => mockSession }));

import { AdminDocumentList } from "./admin-document-list";

const mockFetch = vi.fn<typeof fetch>();
const sampleDocument = {
  documentId: "a7fd73f0-98d9-4ad9-9ab6-f57909af051e",
  title: "Synthetic approved notes",
  locale: "en",
  activeRevisionId: null,
  activeRevisionNumber: null,
  latestRevisionId: "98c61a1c-c78d-4262-95cd-5cab839b28d3",
  latestRevisionNumber: 2,
  latestRevisionState: "draft",
  publicationStatus: "not_published",
  createdAt: "2026-12-07T12:30:00Z",
  approvedAt: null,
  indexedAt: null,
};

beforeEach(() => {
  mockSession.locale = "en";
  mockSession.requestToken = "synthetic-csrf-token";
  mockRouter.replace.mockReset();
  mockFetch.mockReset();
  vi.stubGlobal("fetch", mockFetch);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function respond(
  items: (typeof sampleDocument)[],
  nextCursor: string | null = null,
  previousCursor: string | null = null,
) {
  mockFetch.mockResolvedValue(
    new Response(JSON.stringify({ items, nextCursor, previousCursor }), {
      status: 200,
      headers: { "Content-Type": "application/json" },
    }),
  );
}

describe("AdminDocumentList", () => {
  it.each([
    ["en", "Documents", "Synthetic approved notes", "Draft"],
    ["es", "Documentos", "Synthetic approved notes", "Borrador"],
  ] as const)(
    "renders safe summaries and localized status text in %s",
    async (locale, heading, title, state) => {
      mockSession.locale = locale;
      respond([sampleDocument]);
      render(<AdminDocumentList cursor={null} />);

      expect(await screen.findByRole("heading", { name: heading })).toBeTruthy();
      expect(screen.getByRole("link", { name: title }).getAttribute("href")).toBe(
        `/${locale}/admin/documents/${sampleDocument.documentId}/revisions/${sampleDocument.latestRevisionId}`,
      );
      expect(document.body.textContent).toContain(state);
      expect(document.body.textContent).toContain(
        locale === "en" ? "Not published" : "No publicada",
      );
      expect(screen.queryByText(/Sensitive|private synthetic body/i)).toBeNull();
      expect(mockFetch).toHaveBeenCalledWith(
        new URL("/api/admin/knowledge/documents?limit=20", mockSession.apiBaseUrl),
        expect.objectContaining({ cache: "no-store", credentials: "include" }),
      );
    },
  );

  it("uses the URL cursor and exposes keyset navigation links", async () => {
    respond([sampleDocument], "opaque-next-cursor", "opaque-previous-cursor");
    render(<AdminDocumentList cursor="current-cursor" />);

    const nextLink = await screen.findByRole("link", { name: "Next" });
    expect(nextLink.getAttribute("href")).toBe("/en/admin?cursor=opaque-next-cursor");
    expect(screen.getByRole("link", { name: "Previous" }).getAttribute("href")).toBe(
      "/en/admin?cursor=opaque-previous-cursor",
    );
    expect(mockFetch).toHaveBeenCalledWith(
      new URL(
        "/api/admin/knowledge/documents?limit=20&cursor=current-cursor",
        mockSession.apiBaseUrl,
      ),
      expect.any(Object),
    );
  });

  it("omits pagination links at the first and last page boundaries", async () => {
    respond([sampleDocument]);
    render(<AdminDocumentList cursor={null} />);

    await screen.findByRole("link", { name: sampleDocument.title });
    expect(screen.queryByRole("link", { name: "Previous" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Next" })).toBeNull();
  });

  it("renders distinct empty and empty-page states", async () => {
    respond([]);
    const { rerender } = render(<AdminDocumentList cursor={null} />);
    expect(await screen.findByText("There are no documents yet.")).toBeTruthy();

    respond([]);
    rerender(<AdminDocumentList cursor="older-page" />);
    expect(await screen.findByText("There are no documents on this page.")).toBeTruthy();
  });

  it("shows loading, unavailable and unauthorized states safely", async () => {
    let resolveResponse!: (response: Response) => void;
    mockFetch.mockReturnValue(
      new Promise<Response>((resolve) => {
        resolveResponse = resolve;
      }),
    );
    const { rerender } = render(<AdminDocumentList cursor={null} />);
    expect(screen.getByRole("status").textContent).toBe("Loading documents…");
    resolveResponse(new Response(null, { status: 503 }));
    expect(await screen.findByText("The document list is unavailable.")).toBeTruthy();

    mockFetch.mockResolvedValue(new Response(null, { status: 403 }));
    rerender(<AdminDocumentList cursor="another-page" />);
    expect(await screen.findByText("Your session no longer has access to this list.")).toBeTruthy();
  });

  it("shows a localized rate-limit state", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 429 }));
    render(<AdminDocumentList cursor={null} />);

    expect(
      await screen.findByText("Too many requests. Wait a moment before trying again."),
    ).toBeTruthy();
  });

  it("redirects expired sessions and reports malformed API data without exposing it", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 401 }));
    const { rerender } = render(<AdminDocumentList cursor={null} />);
    await waitFor(() => {
      expect(mockRouter.replace).toHaveBeenCalledWith("/en/admin/login?error=expired");
    });

    mockFetch.mockResolvedValue(
      new Response(JSON.stringify({ error: "private database detail" }), { status: 200 }),
    );
    rerender(<AdminDocumentList cursor="new-query" />);
    expect(await screen.findByText("The document list could not be loaded.")).toBeTruthy();
    expect(screen.queryByText(/private database detail/)).toBeNull();
  });

  it("does not fetch without a session token and retries transient failures", async () => {
    mockSession.requestToken = null;
    const { rerender } = render(<AdminDocumentList cursor={null} />);
    expect(await screen.findByText("The administration service is not available.")).toBeTruthy();
    expect(mockFetch).not.toHaveBeenCalled();

    mockSession.requestToken = "synthetic-csrf-token";
    mockFetch.mockRejectedValueOnce(new TypeError("synthetic network failure"));
    rerender(<AdminDocumentList cursor="retry-query" />);
    expect(await screen.findByText("The document list is unavailable.")).toBeTruthy();
    respond([sampleDocument]);
    screen.getByRole("button", { name: "Try again" }).click();
    await waitFor(() =>
      expect(screen.getByRole("link", { name: sampleDocument.title })).toBeTruthy(),
    );
  });
});
