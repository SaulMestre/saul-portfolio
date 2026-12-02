const { mkdir, writeFile } = require("node:fs/promises");
const { join } = require("node:path");
const { chromium, expect } = require("../frontend/node_modules/@playwright/test");
const axe = require("../frontend/node_modules/axe-core");

const output = process.env.MCP_REFERENCE_EVIDENCE;
const cases = [
  {
    locale: "en",
    title: "Professional portfolio",
    explore: "Explore",
    back: "All projects",
    detail: "The current implementation includes a bilingual web foundation",
  },
  {
    locale: "es",
    title: "Portfolio profesional",
    explore: "Explorar",
    back: "Todos los proyectos",
    detail: "La implementación actual incluye una base web bilingüe",
  },
];

async function verify() {
  if (!output) throw new Error("MCP_REFERENCE_EVIDENCE must be configured");
  await mkdir(output, { recursive: true });
  const browser = await chromium.launch();
  try {
    for (const sample of cases) {
      const page = await browser.newPage({
        viewport: { width: 1440, height: 900 },
        colorScheme: "light",
        reducedMotion: "reduce",
      });
      const browserLog = [];
      page.on("console", (message) => browserLog.push(message.type() + ": " + message.text()));
      page.on("pageerror", (error) => browserLog.push(error.stack ?? error.message));
      try {
        await page.goto("http://localhost:8080/index.html");
        await page
          .getByLabel("Tool", { exact: true })
          .selectOption("list_projects", { timeout: 30000 });
        // The pinned basic-host form contains one JSON input textarea.
        const input = page.locator("form textarea");
        await expect(input).toHaveCount(1);
        await input.fill(JSON.stringify({ locale: sample.locale }));
        await expect(input).toHaveValue(JSON.stringify({ locale: sample.locale }));
        await page.getByRole("button", { name: "Call Tool", exact: true }).click();
        const view = page.frameLocator("iframe").frameLocator("iframe");
        const explore = view.getByRole("button", { name: `${sample.explore}: ${sample.title}` });
        await expect(explore).toBeVisible({ timeout: 30000 });
        await expect(view.getByRole("heading", { name: sample.title })).toBeVisible();
        await expect
          .poll(() => view.locator("html").evaluate((root) => getComputedStyle(root).colorScheme))
          .toBe("light");
        const call = page.waitForRequest(
          (request) =>
            request.url().endsWith("/mcp") &&
            request.method() === "POST" &&
            (request.postData()?.includes('"get_project_details"') ||
              request.headers()["mcp-name"] === "get_project_details"),
        );
        await explore.focus();
        await explore.press("Enter");
        await call;
        await expect(view.getByText(sample.detail, { exact: false })).toBeVisible();
        await expect(view.getByText("ASP.NET Core", { exact: true })).toBeVisible();
        await page.getByTitle("Switch to dark mode").click();
        await expect
          .poll(() => view.locator("html").evaluate((root) => getComputedStyle(root).colorScheme))
          .toBe("dark");
        await page.screenshot({
          path: join(output, `${sample.locale}-detail.png`),
          fullPage: true,
        });
        const back = view.getByRole("button", { name: sample.back });
        await back.focus();
        await back.press("Enter");
        await expect(explore).toBeVisible();
        for (const width of [320, 768, 1440]) {
          await page.setViewportSize({ width, height: 900 });
          await expect(explore).toBeVisible();
          await expect
            .poll(() =>
              view.locator("html").evaluate((root) => root.scrollWidth <= root.clientWidth + 1),
            )
            .toBe(true);
        }
        const violations = await view.locator("main").evaluate(async (main, source) => {
          const script = document.createElement("script");
          script.textContent = source;
          document.head.appendChild(script);
          const result = await window.axe.run(main, {
            runOnly: { type: "tag", values: ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"] },
          });
          return result.violations.map(({ id, impact }) => ({ id, impact }));
        }, axe.source);
        expect(violations).toEqual([]);
        await page.screenshot({ path: join(output, `${sample.locale}-list.png`), fullPage: true });
        console.log(
          `Reference host: ${sample.locale} list, real tool call, detail, keyboard, themes, responsive layout and accessibility passed.`,
        );
      } catch (error) {
        await page.screenshot({ path: join(output, `${sample.locale}-failure.png`), fullPage: true });
        await writeFile(join(output, `${sample.locale}-browser.log`), browserLog.join("\n"));
        throw error;
      } finally {
        await page.close();
      }
    }
  } finally {
    await browser.close();
  }
}

verify().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
