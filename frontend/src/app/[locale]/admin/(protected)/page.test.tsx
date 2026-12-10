import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const mockNotFound = vi.hoisted(() =>
  vi.fn(() => {
    throw new Error("not-found");
  }),
);
vi.mock("next/navigation", () => ({ notFound: mockNotFound }));
vi.mock("../../../../features/admin/admin-document-list", () => ({
  AdminDocumentList: ({ cursor }: { cursor: string | null }) => (
    <div data-testid="admin-document-list" data-cursor={cursor ?? ""} />
  ),
}));

import AdminHomePage from "./page";

afterEach(cleanup);

describe("Protected admin home", () => {
  it.each([
    ["es", "Gestión documental", "Importar documento"],
    ["en", "Document management", "Import document"],
  ] as const)("shows the available %s administration action", async (locale, heading, action) => {
    const page = await AdminHomePage({
      params: Promise.resolve({ locale }),
      searchParams: Promise.resolve({}),
    });
    render(page);

    expect(screen.getByRole("heading", { name: heading })).toBeTruthy();
    expect(screen.getByRole("link", { name: action }).getAttribute("href")).toBe(
      `/${locale}/admin/documents/new`,
    );
    expect(screen.getByTestId("admin-document-list").getAttribute("data-cursor")).toBe("");
  });

  it("passes the URL cursor to the document list", async () => {
    const page = await AdminHomePage({
      params: Promise.resolve({ locale: "en" }),
      searchParams: Promise.resolve({ cursor: "synthetic-cursor" }),
    });
    render(page);

    expect(screen.getByTestId("admin-document-list").getAttribute("data-cursor")).toBe(
      "synthetic-cursor",
    );
  });

  it("rejects unsupported locales", async () => {
    await expect(
      AdminHomePage({
        params: Promise.resolve({ locale: "fr" }),
        searchParams: Promise.resolve({}),
      }),
    ).rejects.toThrow("not-found");
  });
});
