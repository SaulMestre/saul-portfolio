import { expect, test } from "@playwright/test";
import { scanAccessibility } from "./accessibility-scan";

test("walks between milestones and grows with buttons and keyboard", async ({ page }) => {
  await page.goto("/es");
  const story = page.locator("#story");
  const figure = story.locator("[data-stage]");
  await expect(figure).toHaveAttribute("data-stage", "baby");
  await story.getByRole("button", { name: "Siguiente" }).click();
  await expect(story.locator("[data-walking='true']")).toHaveCount(1);
  await expect(figure).toHaveAttribute("data-stage", "child");
  await page.keyboard.press("End");
  await expect(figure).toHaveAttribute("data-stage", "developer", { timeout: 10_000 });
  await expect(story.getByRole("heading", { name: "Y lo que viene" })).toBeVisible();
  await expect(story.getByRole("button", { name: "Siguiente" })).toBeFocused();
});

for (const width of [320, 768, 1440]) {
  test(`keeps the character in view without page overflow at ${width}px`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: "reduce" });
    await page.setViewportSize({ width, height: 900 });
    await page.goto("/es");
    const dots = page.locator("#story .story-dot");
    const stage = page.getByTestId("story-scene");
    for (let index = 0; index < (await dots.count()); index++) {
      await dots.nth(index).click();
      const bounds = await stage.boundingBox();
      const character = await page.locator("#story .story-figure").boundingBox();
      expect(character!.x).toBeGreaterThanOrEqual(bounds!.x);
      expect(character!.x + character!.width).toBeLessThanOrEqual(bounds!.x + bounds!.width);
    }
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth),
    ).toBe(true);
  });
}

test("the open milestone list has no accessibility violations", async ({ page }) => {
  await page.goto("/es");
  await page.getByText("Ver todos los hitos en una lista").click();
  await expect(page.locator(".story-list li")).toHaveCount(7);
  expect(await scanAccessibility(page)).toEqual([]);
});
