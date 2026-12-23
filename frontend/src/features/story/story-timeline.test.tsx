import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { StoryTimeline } from "./story-timeline";

let reducedMotion = false;

beforeEach(() => {
  reducedMotion = false;
  vi.useFakeTimers();
  vi.stubGlobal("matchMedia", () => ({ matches: reducedMotion }));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const controls = () => screen.getByRole("group", { name: "Browse the milestones" });
const button = (name: string | RegExp) => within(controls()).getByRole("button", { name });
const stage = () =>
  screen.getByTestId("story-scene").querySelector("[data-stage]")?.getAttribute("data-stage");
const scene = () => screen.getByTestId("story-scene").firstElementChild as HTMLElement;
const currentStep = () =>
  controls().querySelector("[aria-current='step']")?.getAttribute("aria-label");
const finishLeg = () => act(() => vi.runOnlyPendingTimers());

function swipe(from: number, to: number) {
  const target = screen.getByTestId("story-scene");
  fireEvent.touchStart(target, { changedTouches: [{ clientX: from }] });
  fireEvent.touchEnd(target, { changedTouches: [{ clientX: to }] });
}

describe("StoryTimeline", () => {
  it.each([
    ["es", "Mi historia", "Contenido de ejemplo", "Ver todos los hitos en una lista"],
    ["en", "My story", "Example content", "See every milestone as a list"],
  ] as const)("labels the synthetic %s content and offers a list", (locale, title, label, list) => {
    render(<StoryTimeline locale={locale} />);
    expect(screen.getByRole("heading", { level: 2, name: title })).toBeTruthy();
    expect(screen.getByText(label)).toBeTruthy();
    expect(screen.getByText(list).closest("details")?.querySelectorAll("li")).toHaveLength(7);
  });

  it("shows the new milestone at once and grows the character on arrival", () => {
    render(<StoryTimeline locale="en" />);
    expect(stage()).toBe("baby");
    fireEvent.click(button("Next"));
    expect(currentStep()).toBe("Childhood: The age of asking why");
    expect(scene().dataset.walking).toBe("true");
    expect(stage()).toBe("baby");
    finishLeg();
    expect(stage()).toBe("child");
    expect(scene().dataset.walking).toBe("false");
  });

  it("walks backward and becomes younger again", () => {
    render(<StoryTimeline locale="en" />);
    fireEvent.click(button("Next"));
    finishLeg();
    fireEvent.click(button("Previous"));
    expect(scene().dataset.facing).toBe("backward");
    finishLeg();
    expect(stage()).toBe("baby");
  });

  it("visits every stage when a distant milestone is selected", () => {
    render(<StoryTimeline locale="en" />);
    fireEvent.click(button("Today: And what comes next"));
    const stages = [];
    for (let leg = 0; leg < 6; leg++) {
      finishLeg();
      stages.push(stage());
    }
    expect(stages).toEqual(["child", "child", "student", "developer", "developer", "developer"]);
    expect(scene().dataset.walking).toBe("false");
  });

  it("does not restart the current leg when the visitor picks another milestone", () => {
    render(<StoryTimeline locale="en" />);
    fireEvent.click(button("Next"));
    act(() => vi.advanceTimersByTime(1000));
    fireEvent.click(button("Next"));
    act(() => vi.advanceTimersByTime(500));
    expect(stage()).toBe("child");
    expect(scene().dataset.walking).toBe("true");
  });

  it("keeps both ends focusable but inert", () => {
    render(<StoryTimeline locale="en" />);
    expect(button("Previous").getAttribute("aria-disabled")).toBe("true");
    fireEvent.click(button("Previous"));
    expect(currentStep()).toMatch(/^Start/);
    fireEvent.keyDown(controls(), { key: "End" });
    expect(button("Next").getAttribute("aria-disabled")).toBe("true");
    fireEvent.click(button("Next"));
    expect(currentStep()).toMatch(/^Today/);
  });

  it("supports arrow, Home and End keys without capturing other shortcuts", () => {
    render(<StoryTimeline locale="en" />);
    fireEvent.keyDown(controls(), { key: "ArrowRight" });
    expect(currentStep()).toMatch(/^Childhood/);
    fireEvent.keyDown(controls(), { key: "ArrowLeft" });
    expect(currentStep()).toMatch(/^Start/);
    expect(fireEvent.keyDown(controls(), { key: "ArrowRight", altKey: true })).toBe(true);
    expect(fireEvent.keyDown(controls(), { key: "Tab" })).toBe(true);
    expect(currentStep()).toMatch(/^Start/);
    fireEvent.keyDown(controls(), { key: "End" });
    fireEvent.keyDown(controls(), { key: "Home" });
    expect(currentStep()).toMatch(/^Start/);
  });

  it("follows deliberate swipes only", () => {
    render(<StoryTimeline locale="en" />);
    swipe(200, 100);
    expect(currentStep()).toMatch(/^Childhood/);
    swipe(100, 80);
    expect(currentStep()).toMatch(/^Childhood/);
    swipe(100, 200);
    expect(currentStep()).toMatch(/^Start/);
    fireEvent.touchStart(screen.getByTestId("story-scene"), { changedTouches: [{ clientX: 200 }] });
    fireEvent.touchCancel(screen.getByTestId("story-scene"));
    fireEvent.touchEnd(screen.getByTestId("story-scene"), { changedTouches: [{ clientX: 0 }] });
    expect(currentStep()).toMatch(/^Start/);
  });

  it("arrives without walking when reduced motion is preferred", () => {
    reducedMotion = true;
    render(<StoryTimeline locale="en" />);
    fireEvent.click(button("Today: And what comes next"));
    expect(stage()).toBe("developer");
    expect(scene().dataset.walking).toBe("false");
    expect(vi.getTimerCount()).toBe(0);
  });
});
