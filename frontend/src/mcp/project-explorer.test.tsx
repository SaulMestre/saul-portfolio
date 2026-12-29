import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { ProjectList } from "../features/projects/project-contract";
import { ProjectExplorer } from "./project-explorer";

const summary = { id: "sample", title: "Sample", summary: "Approved summary", href: null };
const list: ProjectList = { locale: "en", projects: [summary] };
const detail = { ...summary, detail: "Approved detail", technologies: ["React"] };
afterEach(cleanup);

describe("ProjectExplorer", () => {
  it("loads details through the supplied capability and returns to the list", async () => {
    const loadDetails = vi.fn().mockResolvedValue(detail);
    render(<ProjectExplorer list={list} loadDetails={loadDetails} />);
    fireEvent.click(screen.getByRole("button", { name: "Explore: Sample" }));
    expect(screen.getByRole("status").textContent).toBe("Loading details…");
    expect(loadDetails).toHaveBeenCalledWith("sample", "en");
    expect(await screen.findByText("Approved detail")).toBeTruthy();
    expect(screen.getByText("React")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "All projects" }));
    expect(screen.queryByText("Approved detail")).toBeNull();
  });

  it("allows retry after invalid results and transport errors", async () => {
    const loadDetails = vi
      .fn()
      .mockResolvedValueOnce({ ...detail, id: "other" })
      .mockResolvedValueOnce({})
      .mockRejectedValueOnce(new Error("Unavailable"))
      .mockResolvedValueOnce(detail);
    render(<ProjectExplorer list={list} loadDetails={loadDetails} />);
    for (let attempt = 0; attempt < 3; attempt++) {
      fireEvent.click(screen.getByRole("button", { name: "Explore: Sample" }));
      await waitFor(() => expect(screen.getByRole("alert").textContent).toContain("Try again"));
    }
    fireEvent.click(screen.getByRole("button", { name: "Explore: Sample" }));
    expect(await screen.findByText("Approved detail")).toBeTruthy();
  });

  it("renders the shared detail view in Spanish without exposing an outbound link", async () => {
    const linked = { ...detail, href: "https://example.com/sample" };
    render(
      <ProjectExplorer
        list={{ locale: "es", projects: [{ ...summary, href: linked.href }] }}
        loadDetails={vi.fn().mockResolvedValue(linked)}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Explorar: Sample" }));
    expect(await screen.findByRole("heading", { name: "Tecnologías" })).toBeTruthy();
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("localizes the empty state", () => {
    render(<ProjectExplorer list={{ locale: "es", projects: [] }} loadDetails={vi.fn()} />);
    expect(screen.getByText("No hay proyectos publicados.")).toBeTruthy();
    expect(screen.queryByRole("button")).toBeNull();
  });
});
