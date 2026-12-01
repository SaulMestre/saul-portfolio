import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { ProjectCard } from "./project-card";

afterEach(cleanup);

const project = { id: "sample", title: "Sample project", description: "Synthetic test content." };

describe("ProjectCard", () => {
  it("renders approved content without inventing a destination", () => {
    render(<ProjectCard project={project} />);
    expect(screen.getByRole("heading", { level: 3 }).textContent).toBe(project.title);
    expect(screen.getByText(project.description)).toBeTruthy();
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("uses the supplied destination and project title as the link name", () => {
    render(<ProjectCard project={{ ...project, href: "/en/projects/sample" }} />);
    expect(screen.getByRole("link", { name: project.title }).getAttribute("href")).toBe(
      "/en/projects/sample",
    );
    expect(screen.getByRole("heading", { level: 3 }).textContent).toBe(project.title);
    expect(screen.getByText(project.description)).toBeTruthy();
  });
});
