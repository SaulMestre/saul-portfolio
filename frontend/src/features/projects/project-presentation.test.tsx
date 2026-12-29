import {
  act,
  cleanup,
  fireEvent,
  render,
  renderHook,
  screen,
  within,
} from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { projectMessages } from "../../localization/project-messages";
import {
  ProjectDetailView,
  ProjectListView,
  ProjectTechnologiesView,
} from "./project-presentation";
import { useProjectDetail } from "./use-project-detail";

const summary = { id: "alpha", title: "Alpha", summary: "Synthetic summary" };
const detail = { ...summary, detail: "Synthetic detail", technologies: ["React", "PostgreSQL"] };
afterEach(cleanup);

describe("shared project views", () => {
  it("opens a listed project through the injected navigation with its trigger", () => {
    const onOpen = vi.fn();
    render(<ProjectListView projects={[summary]} labels={projectMessages.en} onOpen={onOpen} />);
    const button = screen.getByRole("button", { name: "Explore: Alpha" });
    fireEvent.click(button);
    expect(onOpen).toHaveBeenCalledWith("alpha", button);
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("links to the approved destination only when the host allows it", () => {
    const project = { ...detail, href: "https://example.com/alpha" };
    const { rerender } = render(
      <ProjectDetailView project={project} labels={projectMessages.es} />,
    );
    expect(screen.queryByRole("link")).toBeNull();
    rerender(<ProjectDetailView project={project} labels={projectMessages.es} showLink />);
    expect(screen.getByRole("link", { name: "Visitar el proyecto" }).getAttribute("href")).toBe(
      project.href,
    );
    rerender(<ProjectDetailView project={detail} labels={projectMessages.es} showLink />);
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("lists technologies per project", () => {
    render(
      <ProjectTechnologiesView
        projects={[{ projectId: "alpha", title: "Alpha", technologies: ["React"] }]}
        labels={projectMessages.es}
        onOpen={vi.fn()}
      />,
    );
    const list = screen.getByRole("list", { name: "Tecnologías" });
    expect(within(list).getByText("React")).toBeTruthy();
    expect(within(list).getByRole("button", { name: "Explorar: Alpha" })).toBeTruthy();
  });
});

describe("useProjectDetail", () => {
  it("ignores a slower earlier result and anything that arrives after closing", async () => {
    const pending = new Map<string, (value: unknown) => void>();
    const load = (id: string) => new Promise((resolve) => pending.set(id, resolve));
    const { result } = renderHook(() => useProjectDetail(load, "en"));

    act(() => void result.current.open("alpha"));
    act(() => void result.current.open("beta"));
    await act(async () => pending.get("alpha")?.(detail));
    expect(result.current.state).toEqual({ status: "loading", id: "beta" });

    act(() => result.current.close());
    await act(async () => pending.get("beta")?.({ ...detail, id: "beta" }));
    expect(result.current.state).toEqual({ status: "closed" });
  });
});
