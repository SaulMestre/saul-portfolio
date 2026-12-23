import { describe, expect, it } from "vitest";
import { locales } from "../../localization/messages";
import { groupByPeriod, localizeMilestones, storyMilestones } from "./story-milestones";

describe("story milestones", () => {
  it.each(locales)("has complete %s text and unique identifiers", (locale) => {
    const milestones = localizeMilestones(storyMilestones, locale);
    expect(new Set(milestones.map(({ id }) => id)).size).toBe(milestones.length);
    for (const { period, title, description } of milestones) {
      expect(period && title && description).toBeTruthy();
    }
  });

  it("groups only consecutive milestones of the same period", () => {
    const [first, second, third] = localizeMilestones(storyMilestones, "en");
    const groups = groupByPeriod([
      { ...first, period: "2020" },
      { ...second, period: "2020" },
      { ...third, period: "2021" },
    ]);
    expect(groups.map(({ period, milestones }) => [period, milestones.length])).toEqual([
      ["2020", 2],
      ["2021", 1],
    ]);
  });
});
