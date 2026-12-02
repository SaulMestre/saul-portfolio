import { expect, test } from "@playwright/test";

const locales = [
  {
    path: "es",
    heading: "Pregúntame",
    projects: "Proyectos destacados",
    unavailable: "Los proyectos no están disponibles en este momento.",
  },
  {
    path: "en",
    heading: "Ask me",
    projects: "Featured projects",
    unavailable: "Projects are currently unavailable.",
  },
] as const;

for (const locale of locales) {
  for (const colorScheme of ["light", "dark"] as const) {
    test(`chat-first home: ${locale.path} / ${colorScheme}`, async ({ page }) => {
      await page.emulateMedia({ colorScheme, reducedMotion: "reduce" });
      await page.goto("/" + locale.path);
      const main = page.getByRole("main");
      const heading = main.getByRole("heading", { level: 1, name: locale.heading });
      const question = main.getByRole("textbox");
      const projects = main.getByRole("heading", { level: 2, name: locale.projects });
      await expect(main.getByRole("heading", { level: 1 })).toHaveCount(1);
      await expect(question).toBeDisabled();
      await expect(question).toHaveValue("");
      await expect(main.locator("form")).toHaveCount(0);
      await expect(main.getByRole("button")).toHaveCount(0);
      await expect(main.getByRole("link")).toHaveCount(0);
      await expect(main.getByText(locale.unavailable)).toBeVisible();

      for (const width of [320, 768, 1440]) {
        await page.setViewportSize({ width, height: 900 });
        await expect(heading).toBeVisible();
        await expect(question).toBeVisible();
        await expect(projects).toBeVisible();
        const positions = await main
          .locator("h1, textarea, h2")
          .evaluateAll((nodes) => nodes.map((node) => node.getBoundingClientRect().top));
        expect(positions).toHaveLength(3);
        expect(positions[0]).toBeLessThan(positions[1]);
        expect(positions[1]).toBeLessThan(positions[2]);
        expect(
          await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth),
        ).toBe(true);
      }
    });
  }
}
