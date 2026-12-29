import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mockNotFound = vi.hoisted(() =>
  vi.fn(() => {
    throw new Error("not-found");
  }),
);
vi.mock("next/navigation", () => ({ notFound: mockNotFound }));
vi.mock("../../../../../../../../features/admin/admin-revision-review", () => ({
  AdminRevisionReview: ({ documentId, revisionId }: { documentId: string; revisionId: string }) => (
    <div>{`${documentId}:${revisionId}`}</div>
  ),
}));

import RevisionPage from "./page";

afterEach(cleanup);

describe("RevisionPage", () => {
  it("passes the localized document and revision IDs to the review screen", async () => {
    const documentId = "a7fd73f0-98d9-4ad9-9ab6-f57909af051e";
    const revisionId = "98c61a1c-c78d-4262-95cd-5cab839b28d3";
    const page = await RevisionPage({
      params: Promise.resolve({ locale: "es", documentId, revisionId }),
    });
    render(page);
    expect(screen.getByText(`${documentId}:${revisionId}`)).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Volver a todos los documentos" }).getAttribute("href"),
    ).toBe("/es/admin");
  });

  it("rejects malformed identifiers and unsupported locales", async () => {
    await expect(
      RevisionPage({
        params: Promise.resolve({
          locale: "en",
          documentId: "invalid",
          revisionId: "98c61a1c-c78d-4262-95cd-5cab839b28d3",
        }),
      }),
    ).rejects.toThrow("not-found");
    await expect(
      RevisionPage({
        params: Promise.resolve({
          locale: "fr",
          documentId: "a7fd73f0-98d9-4ad9-9ab6-f57909af051e",
          revisionId: "98c61a1c-c78d-4262-95cd-5cab839b28d3",
        }),
      }),
    ).rejects.toThrow("not-found");
  });
});
