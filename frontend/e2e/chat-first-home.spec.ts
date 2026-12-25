import { expect, test } from "@playwright/test";

const locales = [
  {
    path: "es",
    heading: "Hola, soy Saül. Construyo ideas.",
    ask: "Pregúntame",
    projects: "Proyectos destacados",
    linked: "Proyecto de prueba",
    unlinked: "Proyecto sin enlace",
    unavailable: "El asistente todavía no está disponible.",
  },
  {
    path: "en",
    heading: "Hi, I’m Saül. I build ideas.",
    ask: "Ask me",
    projects: "Featured projects",
    linked: "Test project",
    unlinked: "Unlinked project",
    unavailable: "The assistant is not available yet.",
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
      await expect(main.locator("#ask").getByRole("button")).toHaveCount(0);
      await expect(main.getByRole("link")).toHaveCount(3);
      await expect(main.getByRole("link", { name: locale.linked })).toHaveAttribute(
        "href",
        "https://example.com/portfolio-test",
      );
      await expect(main.getByRole("heading", { name: locale.unlinked })).toBeVisible();
      await expect(main.getByRole("link", { name: locale.unlinked })).toHaveCount(0);
      await expect(main.getByRole("link", { name: locale.ask })).toHaveAttribute("href", "#ask");
      await main.getByRole("link", { name: locale.ask }).click();
      await expect(page).toHaveURL(/#ask$/);
      await expect(main.getByText(locale.unavailable)).toBeVisible();

      for (const width of [320, 768, 1440]) {
        await page.setViewportSize({ width, height: 900 });
        await expect(heading).toBeVisible();
        await expect(question).toBeVisible();
        await expect(projects).toBeVisible();
        const positions = await Promise.all(
          [heading, question, projects].map((locator) =>
            locator.evaluate((node) => node.getBoundingClientRect().top),
          ),
        );
        expect(positions[0]).toBeLessThan(positions[1]);
        expect(positions[1]).toBeLessThan(positions[2]);
        expect(
          await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth),
        ).toBe(true);
      }
    });
  }
}
