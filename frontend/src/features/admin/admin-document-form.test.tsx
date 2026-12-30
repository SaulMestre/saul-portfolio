import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { mockPush, mockReplace, mockSession } = vi.hoisted(() => ({
  mockPush: vi.fn(),
  mockReplace: vi.fn(),
  mockSession: {
    apiBaseUrl: "http://127.0.0.1:5080",
    locale: "en" as "en" | "es",
    requestToken: "synthetic-csrf-token" as string | null,
  },
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: mockPush, replace: mockReplace }),
}));

vi.mock("./admin-session-context", () => ({
  useAdminSession: () => mockSession,
}));

import { AdminDocumentForm } from "./admin-document-form";

const mockFetch = vi.fn<typeof fetch>();

beforeEach(() => {
  mockSession.locale = "en";
  mockSession.requestToken = "synthetic-csrf-token";
  mockPush.mockReset();
  mockReplace.mockReset();
  mockFetch.mockReset();
  vi.stubGlobal("fetch", mockFetch);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function chooseFile(name = "notes.md", contents = "# Synthetic document") {
  const file = new File([contents], name, { type: "text/markdown" });
  fireEvent.change(screen.getByLabelText("Markdown or text file"), {
    target: { files: [file] },
  });
}

describe("AdminDocumentForm", () => {
  it("rejects unsupported file types without discarding safe metadata", async () => {
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Approved notes" } });
    chooseFile("notes.pdf");
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Choose a Markdown or plain-text file.",
    );
    expect((screen.getByLabelText("Title") as HTMLInputElement).value).toBe("Approved notes");
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("requires a non-empty title before submission", async () => {
    render(<AdminDocumentForm />);
    chooseFile();
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Enter a title of no more than 200 characters.",
    );
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("submits a valid upload and opens the returned revision", async () => {
    mockFetch.mockResolvedValue(
      new Response(
        JSON.stringify({
          documentId: "7eb7d7a2-22f1-46c9-94dd-ff73f5125ae9",
          revisionId: "98c61a1c-c78d-d262-75cd-5cab839b28d3",
          code: "imported",
        }),
        { status: 201, headers: { "Content-Type": "application/json" } },
      ),
    );
    render(<AdminDocumentForm documentId="7eb7d7a2-22f1-46c9-94dd-ff73f5125ae9" />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Approved notes" } });
    fireEvent.change(screen.getByLabelText("Source reference (optional)"), {
      target: { value: "owner-upload" },
    });
    chooseFile();
    expect(screen.getByRole("heading", { name: "Upload new version" })).toBeTruthy();
    expect(screen.getByText(/published version remains available/)).toBeTruthy();
    fireEvent.submit(screen.getByRole("button", { name: "Upload new version" }).closest("form")!);

    await waitFor(() => {
      expect(mockFetch).toHaveBeenCalledOnce();
      expect(mockPush).toHaveBeenCalledWith(
        "/en/admin/documents/7eb7d7a2-22f1-46c9-94dd-ff73f5125ae9/revisions/98c61a1c-c78d-d262-75cd-5cab839b28d3",
      );
    });
    const [, options] = mockFetch.mock.calls[0];
    expect(options?.headers).toMatchObject({
      "X-CSRF-TOKEN": "synthetic-csrf-token",
      "Idempotency-Key": expect.any(String),
    });
    expect(options?.credentials).toBe("include");
    expect(options?.body).toBeInstanceOf(FormData);
    expect((options?.body as FormData).get("documentId")).toBe(
      "7eb7d7a2-22f1-46c9-94dd-ff73f5125ae9",
    );
  });

  it("prevents duplicate submissions while the request is pending", async () => {
    let resolveUpload!: (response: Response) => void;
    mockFetch.mockReturnValue(
      new Promise<Response>((resolve) => {
        resolveUpload = resolve;
      }),
    );
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile();
    const form = screen.getByRole("button", { name: "Import document" }).closest("form")!;
    fireEvent.submit(form);

    expect(
      screen.getByRole("button", { name: "Importing document…" }).hasAttribute("disabled"),
    ).toBe(true);
    fireEvent.submit(form);
    expect(mockFetch).toHaveBeenCalledOnce();

    resolveUpload(
      new Response(
        JSON.stringify({
          documentId: "a7fd73f0-98d9-ead9-0ab6-f57909af051e",
          revisionId: "98c61a1c-c78d-d262-75cd-5cab839b28d3",
          code: "imported",
        }),
        { status: 201, headers: { "Content-Type": "application/json" } },
      ),
    );
    await waitFor(() => expect(mockPush).toHaveBeenCalledOnce());
  });

  it("keeps the form values and maps server validation errors", async () => {
    mockFetch.mockResolvedValue(
      new Response(JSON.stringify({ code: "invalid_encoding" }), {
        status: 400,
        headers: { "Content-Type": "application/problem+json" },
      }),
    );
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile();
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);

    expect((await screen.findByRole("alert")).textContent).toContain(
      "The file must use valid UTF-8 encoding.",
    );
    expect((screen.getByLabelText("Title") as HTMLInputElement).value).toBe("Synthetic title");
    expect(mockPush).not.toHaveBeenCalled();
  });

  it("redirects to sign-in when the session has expired", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 401 }));
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile();
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith("/en/admin/login?error=expired");
    });
  });

  it.each([
    ["invalid_document", "Review the document details and content."],
    ["invalid_project_metadata", "Review the project metadata at the start of the document."],
    ["request_too_large", "The file cannot exceed 256 KiB."],
    ["idempotency_conflict", "The request changed. Submit again to create a new revision."],
    ["admin_unavailable", "The document service is unavailable. Try again later."],
    ["admin_configuration_incomplete", "The document service is unavailable. Try again later."],
    ["unknown_error", "The document could not be imported. Please try again."],
  ])("localizes the %s server outcome", async (code, expectedMessage) => {
    mockFetch.mockResolvedValue(
      new Response(JSON.stringify({ code }), {
        status: code === "admin_unavailable" ? 503 : 400,
        headers: { "Content-Type": "application/problem+json" },
      }),
    );
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile();
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);

    expect((await screen.findByRole("alert")).textContent).toContain(expectedMessage);
  });

  it("validates missing files, oversized files and oversized source references", async () => {
    const form = <AdminDocumentForm />;
    const { rerender } = render(form);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect((await screen.findByRole("alert")).textContent).toContain("Choose a file to import.");

    rerender(form);
    fireEvent.change(screen.getByLabelText("Source reference (optional)"), {
      target: { value: "x".repeat(2001) },
    });
    expect(
      (screen.getByLabelText("Source reference (optional)") as HTMLInputElement).value,
    ).toHaveLength(2001);
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The source reference cannot exceed 2000 characters.",
    );
  });

  it("rejects empty and oversized files before contacting the API", async () => {
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile("empty.md", "");
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect((await screen.findByRole("alert")).textContent).toContain(
      "Review the document details and content.",
    );

    fireEvent.change(screen.getByLabelText("Markdown or text file"), {
      target: { files: [new File(["x".repeat(256 * 1024 + 1)], "large.txt")] },
    });
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The file cannot exceed 256 KiB.",
    );
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("maps malformed success responses and network failures to safe messages", async () => {
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile();
    mockFetch.mockResolvedValue(
      new Response(JSON.stringify({ unexpected: true }), { status: 201 }),
    );
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The document service is unavailable.",
    );

    mockFetch.mockRejectedValue(new TypeError("synthetic network failure"));
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect((await screen.findByRole("alert")).textContent).toContain(
      "The document service is unavailable. Try again later.",
    );
  });

  it("does not display malformed API error bodies", async () => {
    mockFetch.mockResolvedValue(new Response("{", { status: 400 }));
    render(<AdminDocumentForm />);
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Synthetic title" } });
    chooseFile();
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);

    expect((await screen.findByRole("alert")).textContent).toContain(
      "The document could not be imported. Please try again.",
    );
  });

  it("does not submit without an antiforgery token", () => {
    mockSession.requestToken = null;
    render(<AdminDocumentForm />);

    expect(screen.getByRole("button", { name: "Import document" }).hasAttribute("disabled")).toBe(
      true,
    );
    fireEvent.submit(screen.getByRole("button", { name: "Import document" }).closest("form")!);
    expect(mockFetch).not.toHaveBeenCalled();
  });
});
