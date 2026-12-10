import { describe, expect, it, vi } from "vitest";

const mockNotFound = vi.hoisted(() =>
  vi.fn(() => {
    throw new Error("not-found");
  }),
);
vi.mock("next/navigation", () => ({ notFound: mockNotFound }));

import AdminLayout, { generateMetadata } from "./layout";

describe("Admin route layout", () => {
  it.each([
    ["es", "Acceso de administración"],
    ["en", "Administrator sign-in"],
  ] as const)("marks the %s admin routes private", async (locale, title) => {
    const metadata = await generateMetadata({ params: Promise.resolve({ locale }) });
    expect(metadata.title).toBe(title);
    expect(metadata.robots).toEqual({ index: false, follow: false });
  });

  it("renders a private child without public site navigation", () => {
    const child = <main>Private login</main>;
    expect(AdminLayout({ children: child })).toBe(child);
  });

  it("rejects unsupported locales", async () => {
    await expect(generateMetadata({ params: Promise.resolve({ locale: "fr" }) })).rejects.toThrow(
      "not-found",
    );
    expect(mockNotFound).toHaveBeenCalled();
  });
});
