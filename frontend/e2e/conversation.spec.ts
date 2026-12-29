import { expect, test, type Page } from "@playwright/test";
import { scanAccessibility } from "./accessibility-scan";

const locales = [
  {
    path: "es",
    label: "¿Qué quieres saber sobre mí?",
    send: "Enviar",
    reset: "Empezar de nuevo",
    suggestion: "¿Qué proyectos has creado?",
    cleared: "Conversación borrada.",
    busy: "El asistente está ocupado ahora mismo.",
    unavailable: "El asistente todavía no está disponible.",
  },
  {
    path: "en",
    label: "What would you like to know about me?",
    send: "Send",
    reset: "Start over",
    suggestion: "What have you built?",
    cleared: "Conversation cleared.",
    busy: "The assistant is busy right now.",
    unavailable: "The assistant is not available yet.",
  },
] as const;

const conversationId = "c1fd117d-1c96-4224-9f31-b552541ab0e8";

async function mockAssistant(page: Page, available: boolean) {
  const messages: string[] = [];
  await page.route("**/api/conversations/status", (route) =>
    route.fulfill({ json: { available } }),
  );
  await page.route("**/api/conversations/messages", async (route) => {
    const body = route.request().postDataJSON() as { requestId: string; message: string };
    messages.push(body.message);
    if (body.message === "busy") {
      return route.fulfill({
        status: 503,
        headers: { "Retry-After": "5" },
        json: { type: "conversation.busy", status: 503, code: "conversation.busy" },
      });
    }
    return route.fulfill({
      json: {
        conversationId,
        requestId: body.requestId,
        outcome: "supported",
        answer: `Synthetic answer for: ${body.message}`,
        sources: [{ id: conversationId, title: "Synthetic source", locale: "en", url: null }],
        events: [{ type: "knowledge", status: "supported" }],
      },
    });
  });
  await page.route(`**/api/conversations/${conversationId}`, (route) =>
    route.fulfill({ status: 204 }),
  );
  return messages;
}

for (const locale of locales) {
  for (const colorScheme of ["light", "dark"] as const) {
    test(`keyboard-only conversation: ${locale.path} / ${colorScheme}`, async ({ page }) => {
      await page.emulateMedia({ colorScheme, reducedMotion: "reduce" });
      const messages = await mockAssistant(page, true);
      await page.goto(`/${locale.path}`);
      const main = page.getByRole("main");
      const field = main.getByRole("textbox", { name: locale.label });
      await expect(field).toBeEnabled();

      await field.focus();
      await page.keyboard.type("Synthetic question?");
      await page.keyboard.press("Tab");
      await expect(main.getByRole("button", { name: locale.send })).toBeFocused();
      await page.keyboard.press("Enter");

      const log = main.getByRole("log");
      await expect(log).toContainText("Synthetic question?");
      await expect(log).toContainText("Synthetic answer for: Synthetic question?");
      await expect(log).toContainText("Synthetic source");
      await expect(field).toHaveValue("");
      expect(messages).toEqual(["Synthetic question?"]);

      await main.getByRole("button", { name: locale.reset }).focus();
      await page.keyboard.press("Enter");
      await expect(main.getByRole("status")).toContainText(locale.cleared);
      await expect(log).not.toContainText("Synthetic answer");

      for (const width of [320, 768, 1440]) {
        await page.setViewportSize({ width, height: 900 });
        await expect(field).toBeVisible();
        expect(
          await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth),
        ).toBe(true);
      }
    });
  }

  test(`suggested question fills without sending and busy state is localized: ${locale.path}`, async ({
    page,
  }) => {
    const messages = await mockAssistant(page, true);
    await page.goto(`/${locale.path}`);
    const main = page.getByRole("main");
    const field = main.getByRole("textbox", { name: locale.label });
    await main.getByRole("button", { name: locale.suggestion }).click();
    await expect(field).toHaveValue(locale.suggestion);
    expect(messages).toEqual([]);

    await field.fill("busy");
    await main.getByRole("button", { name: locale.send }).click();
    await expect(main.getByRole("alert")).toContainText(locale.busy);
  });

  for (const colorScheme of ["light", "dark"] as const) {
    test(`enabled conversation has no WCAG violations: ${locale.path} / ${colorScheme}`, async ({
      page,
    }) => {
      await page.emulateMedia({ colorScheme });
      await mockAssistant(page, true);
      await page.goto(`/${locale.path}`);
      const main = page.getByRole("main");
      await main.getByRole("textbox", { name: locale.label }).fill("Synthetic question?");
      await main.getByRole("button", { name: locale.send }).click();
      await expect(main.getByRole("log")).toContainText("Synthetic source");
      expect(await scanAccessibility(page)).toEqual([]);
    });
  }

  test(`unavailable assistant submits nothing: ${locale.path}`, async ({ page }) => {
    const messages = await mockAssistant(page, false);
    await page.goto(`/${locale.path}`);
    const main = page.getByRole("main");
    await expect(main.getByText(locale.unavailable)).toBeVisible();
    await expect(main.getByRole("textbox", { name: locale.label })).toBeDisabled();
    await expect(main.locator("form")).toHaveCount(0);
    expect(messages).toEqual([]);
  });
}

const project = { id: "synthetic", title: "Synthetic project", summary: "Synthetic summary" };

for (const viewport of [
  { width: 1440, height: 900 },
  { width: 320, height: 720 },
]) {
  test(`project view expands accessibly at ${viewport.width}px`, async ({ page }) => {
    await page.setViewportSize(viewport);
    await page.route("**/api/conversations/status", (route) =>
      route.fulfill({
        json: { available: true, contractVersion: 2, streamingAvailable: false },
      }),
    );
    await page.route("**/api/conversations/messages", (route) =>
      route.fulfill({
        json: {
          conversationId,
          requestId: (route.request().postDataJSON() as { requestId: string }).requestId,
          outcome: "supported",
          answer: "Synthetic grounded answer.",
          sources: [{ id: conversationId, title: "Synthetic source", locale: "en", url: null }],
          events: [{ type: "knowledge", status: "supported" }],
          sourceGroups: [
            {
              documentId: conversationId,
              revisionId: conversationId,
              title: "Synthetic source",
              locale: "en",
              passageIds: [conversationId],
            },
          ],
          presentations: [
            { version: 1, kind: "projectList", data: { locale: "en", projects: [project] } },
          ],
        },
      }),
    );
    await page.route("**/api/projects/synthetic?locale=en", (route) =>
      route.fulfill({
        json: { ...project, detail: "Synthetic detail", technologies: ["React", "PostgreSQL"] },
      }),
    );

    await page.goto("/en");
    const main = page.getByRole("main");
    const field = main.getByRole("textbox", { name: locales[1].label });
    await field.fill("Which projects?");
    await main.getByRole("button", { name: locales[1].send }).click();
    const open = main.getByRole("button", { name: "Explore: Synthetic project" });
    await open.focus();
    await page.keyboard.press("Enter");

    const panel = main.getByRole("region", { name: "Project details" });
    await expect(panel).toBeFocused();
    await expect(panel).toContainText("Synthetic detail");
    await expect(field).toBeEnabled();
    const [panelBox, fieldBox, logBox] = await Promise.all([
      panel.boundingBox(),
      field.boundingBox(),
      main.getByRole("log").boundingBox(),
    ]);
    if (!panelBox || !fieldBox || !logBox) throw new Error("Expected a visible layout.");
    if (viewport.width >= 1024) {
      expect(panelBox.x).toBeGreaterThanOrEqual(logBox.x + logBox.width);
    } else {
      expect(panelBox.y + panelBox.height).toBeLessThanOrEqual(fieldBox.y);
    }
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth),
    ).toBe(true);
    expect(await scanAccessibility(page)).toEqual([]);

    await page.keyboard.press("Escape");
    await expect(panel).toHaveCount(0);
    await expect(open).toBeFocused();
  });
}
