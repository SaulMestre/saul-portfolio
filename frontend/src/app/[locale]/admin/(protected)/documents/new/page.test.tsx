import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mockNotFound = vi.hoisted(() =>
  vi.fn(() => {
    throw new Error("not-found");
  }),
);
vi.mock("next/navigation", () => ({ notFound: mockNotFound }));
vi.mock("../../../../../../features/admin/admin-document-form", () => ({
  AdminDocumentForm: ({ documentId }: { documentId?: string }) => (
    <div data-document-id={documentId ?? ""}>document form</div>
  ),
}));

import NewDocumentPage from "./page";

afterEach(cleanup);

describe("NewDocumentPage", () => {
  it("passes the selected document ID for a new revision", async () => {
    const page = await NewDocumentPage({
      params: Promise.resolve({ locale: "en" }),
      searchParams: Promise.resolve({ documentId: "7eb7d7a2-22f1-46c9-94dd-ff73f5125ae9" }),
    });
    render(page);
    expect(screen.getByText("document form").getAttribute("data-document-id")).toBe(
      "7eb7d7a2-22f1-46c9-94dd-ff73f5125ae9",
    );
  });

  it("rejects malformed or repeated document IDs", async () => {
    await expect(
      NewDocumentPage({
        params: Promise.resolve({ locale: "en" }),
        searchParams: Promise.resolve({ documentId: "not-an-id" }),
      }),
    ).rejects.toThrow("not-found");

    await expect(
      NewDocumentPage({
        params: Promise.resolve({ locale: "en" }),
        searchParams: Promise.resolve({ documentId: ["one", "two"] }),
      }),
    ).rejects.toThrow("not-found");
  });
});
