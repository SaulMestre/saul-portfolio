import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { FeaturedProjects } from "./featured-projects";

afterEach(cleanup);

describe("FeaturedProjects", () => {
  it.each([
    ["es", "Proyectos destacados", "Los proyectos se publicarán próximamente."],
    ["en", "Featured projects", "Projects will be published soon."],
  ] as const)("renders a truthful empty state in %s", (locale, heading, empty) => {
    render(<FeaturedProjects locale={locale} projects={[]} />);
    expect(screen.getByRole("heading", { level: 2 }).textContent).toBe(heading);
    expect(screen.getByText(empty)).toBeTruthy();
    expect(screen.queryByRole("list")).toBeNull();
    expect(screen.queryByRole("link")).toBeNull();
  });

  it.each([
    ["es", "Los proyectos no están disponibles en este momento."],
    ["en", "Projects are currently unavailable."],
  ] as const)("distinguishes an unavailable catalog in %s", (locale, unavailable) => {
    render(<FeaturedProjects locale={locale} projects={null} />);
    expect(screen.getByText(unavailable)).toBeTruthy();
    expect(screen.queryByRole("list")).toBeNull();
  });

  it("renders each supplied project and only the supplied link", () => {
    render(
      <FeaturedProjects
        locale="en"
        projects={[
          { id: "first", title: "First", description: "First sample.", href: "/en/projects/first" },
          { id: "second", title: "Second", description: "Second sample." },
        ]}
      />,
    );
    expect(screen.getAllByRole("listitem")).toHaveLength(2);
    expect(screen.getAllByRole("heading", { level: 3 }).map((node) => node.textContent)).toEqual([
      "First",
      "Second",
    ]);
    expect(screen.getAllByRole("link")).toHaveLength(1);
    expect(screen.queryByText("Projects will be published soon.")).toBeNull();
  });
});
