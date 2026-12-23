import { describe, expect, it } from "vitest";
import { arriveAt, completeLeg, initialJourney, isWalking, selectMilestone } from "./journey";

describe("journey", () => {
  it("walks one leg to the next milestone and stops", () => {
    const walking = selectMilestone(initialJourney, 1);
    expect(walking).toMatchObject({ reached: 0, heading: 1, facing: "forward" });
    expect(isWalking(walking)).toBe(true);
    expect(isWalking(completeLeg(walking))).toBe(false);
  });

  it("passes through every intermediate milestone", () => {
    let journey = selectMilestone(initialJourney, 3);
    const visited = [];
    while (isWalking(journey)) {
      journey = completeLeg(journey);
      visited.push(journey.reached);
    }
    expect(visited).toEqual([1, 2, 3]);
  });

  it("finishes the current leg before turning back", () => {
    const redirected = selectMilestone(selectMilestone(initialJourney, 2), 0);
    expect(redirected).toMatchObject({ reached: 0, heading: 1, target: 0 });
    const returning = completeLeg(redirected);
    expect(returning).toMatchObject({ reached: 1, heading: 0, facing: "backward" });
    expect(completeLeg(returning)).toMatchObject({ reached: 0, heading: 0 });
  });

  it("stays still when the current milestone is selected again", () => {
    expect(isWalking(selectMilestone(initialJourney, 0))).toBe(false);
  });

  it("arrives immediately without walking", () => {
    const arrived = arriveAt(initialJourney, 4);
    expect(arrived).toMatchObject({ reached: 4, heading: 4, target: 4, legDurationMs: 0 });
    expect(isWalking(arrived)).toBe(false);
  });
});
