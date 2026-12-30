import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { mockReplace, mockSession } = vi.hoisted(() => ({
  mockReplace: vi.fn(),
  mockSession: {
    apiBaseUrl: "http://127.0.0.1:5080",
    locale: "en" as "en" | "es",
    requestToken: "synthetic-csrf-token" as string | null,
  },
}));

vi.mock("next/navigation", () => {
  const router = { replace: mockReplace };
  return { useRouter: () => router };
});

vi.mock("./admin-session-context", () => ({
  useAdminSession: () => mockSession,
}));

import { AdminRevisionReview } from "./admin-revision-review";

const mockFetch = vi.fn<typeof fetch>();

beforeEach(() => {
  mockReplace.mockReset();
  mockFetch.mockReset();
  vi.stubGlobal("fetch", mockFetch);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const review = {
  documentId: "a7fd73f0-98d9-ead9-0ab6-f57909af051e",
  revisionId: "98c61a1c-c78d-d262-75cd-5cab839b28d3",
  revisionNumber: 1,
  title: "Synthetic notes",
  locale: "en",
  sourceReference: "owner-upload",
  contentHash: "a".repeat(64),
  createdAt: "2026-12-07T12:00:00Z",
  approvedAt: null,
  indexedAt: null,
  isPublished: false,
  content: "<script>synthetic()</script>\n<a href='https://invalid.example'>text</a>",
};

describe("AdminRevisionReview", () => {
  it("announces while the revision is loading", () => {
    mockFetch.mockReturnValue(new Promise<Response>(() => {}));
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);

    expect(screen.getByRole("status").textContent).toBe("Checking your session…");
  });

  it("shows revision content as inert text", async () => {
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(JSON.stringify(review), {
          status: 200,
          headers: { "Content-Type": "application/json" },
        }),
      ),
    );
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);

    const content = await screen.findByLabelText("Document content");
    expect(content.tagName).toBe("PRE");
    expect(content.textContent).toContain("<script>synthetic()</script>");
    expect(content.querySelector("script, a")).toBeNull();
    expect(screen.getByRole("heading", { name: "Synthetic notes" })).toBeTruthy();
  });

  it("shows review dates when approval and indexing are complete", async () => {
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(
          JSON.stringify({
            ...review,
            approvedAt: "2026-12-07T13:00:00Z",
            indexedAt: "2026-12-07T13:05:00Z",
            isPublished: true,
          }),
          { status: 200, headers: { "Content-Type": "application/json" } },
        ),
      ),
    );
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);

    expect(await screen.findByText("Published", { selector: "dd" })).toBeTruthy();
    expect(screen.queryByText("Not approved")).toBeNull();
    expect(screen.queryByText("Not indexed")).toBeNull();
  });

  it("reloads the persisted review after publication without a page reload", async () => {
    mockFetch
      .mockResolvedValueOnce(new Response(JSON.stringify(review)))
      .mockResolvedValueOnce(
        new Response(
          JSON.stringify({
            code: "published",
            documentId: review.documentId,
            revisionId: review.revisionId,
          }),
        ),
      )
      .mockResolvedValueOnce(
        new Response(
          JSON.stringify({
            ...review,
            isPublished: true,
            approvedAt: "2026-12-07T13:00:00Z",
            indexedAt: "2026-12-07T13:05:00Z",
          }),
        ),
      );
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);
    fireEvent.click(await screen.findByRole("button", { name: "Publish revision" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm publish" }));
    expect(await screen.findByText("Published", { selector: "dd" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Publish revision" })).toBeNull();
    expect(screen.getByRole("button", { name: "Reindex document" })).toBeTruthy();
    expect(screen.getByText("Revision published.")).toBeTruthy();
    expect(mockFetch).toHaveBeenCalledTimes(3);
  });

  it("shows not-found and unavailable states without exposing response text", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 404 }));
    const { unmount } = render(
      <AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />,
    );
    expect((await screen.findByRole("alert")).textContent).toContain(
      "This revision was not found.",
    );

    unmount();
    mockFetch.mockResolvedValue(new Response("private database error", { status: 503 }));
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);
    await waitFor(() => {
      expect(screen.getByRole("alert").textContent).toContain(
        "The document service is unavailable.",
      );
    });
    expect(screen.queryByText("private database error")).toBeNull();
  });

  it("redirects to sign-in on an expired session", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 401 }));
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith("/en/admin/login?error=expired");
    });
  });

  it.each([
    [403, null, "The revision could not be loaded."],
    [200, JSON.stringify({ malformed: true }), "The document service is unavailable."],
    [200, "{", "The revision could not be loaded."],
  ])("maps unexpected review outcomes to safe UI copy", async (status, body, expected) => {
    mockFetch.mockImplementation(() =>
      Promise.resolve(
        new Response(body, { status, headers: { "Content-Type": "application/json" } }),
      ),
    );
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);

    expect((await screen.findByRole("alert")).textContent).toContain(expected);
  });

  it("shows an unavailable state for network failures", async () => {
    mockFetch.mockRejectedValue(new TypeError("synthetic network failure"));
    render(<AdminRevisionReview documentId={review.documentId} revisionId={review.revisionId} />);

    expect((await screen.findByRole("alert")).textContent).toContain(
      "The document service is unavailable.",
    );
  });
});
