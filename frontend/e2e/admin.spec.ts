import { expect, test } from "@playwright/test";
import { scanAccessibility } from "./accessibility-scan";

const locales = [
  {
    locale: "es",
    heading: "Gestión documental",
    loginHeading: "Acceso de administración",
    expiredSession: "La sesión ha caducado. Inicia sesión de nuevo.",
    title: "Synthetic owner handbook",
    publish: "Publicar revisión",
    confirmPublish: "Confirmar publicación",
    confirmPublishButton: "Confirmar publicación",
    published: "Revisión publicada.",
    reindex: "Reindexar documento",
    uploadRevision: "Subir nueva versión",
    staged: "La nueva revisión está lista como borrador.",
    reviewStaged: "Revisar borrador preparado",
    retract: "Retirar documento",
    confirmRetraction: "Confirmar retirada",
    retracted: "Documento retirado.",
    importHeading: "Importar documento",
    importButton: "Importar documento",
    titleLabel: "Título",
    fileLabel: "Archivo Markdown o de texto",
    importedTitle: "Synthetic imported document",
    contentLabel: "Contenido del documento",
    approvalPending: "Pendiente de aprobación",
  },
  {
    locale: "en",
    heading: "Document management",
    loginHeading: "Administrator sign-in",
    expiredSession: "Your session has expired. Sign in again.",
    title: "Synthetic owner handbook",
    publish: "Publish revision",
    confirmPublish: "Confirm publication",
    confirmPublishButton: "Confirm publish",
    published: "Revision published.",
    reindex: "Reindex document",
    uploadRevision: "Upload new version",
    staged: "A new draft is ready.",
    reviewStaged: "Review staged draft",
    retract: "Retract document",
    confirmRetraction: "Confirm retraction",
    retracted: "Document retracted.",
    importHeading: "Import document",
    importButton: "Import document",
    titleLabel: "Title",
    fileLabel: "Markdown or text file",
    importedTitle: "Synthetic imported document",
    contentLabel: "Document content",
    approvalPending: "Not approved",
  },
] as const;

for (const copy of locales) {
  test(`owner document journey is localized and keyboard accessible (${copy.locale})`, async ({
    context,
    page,
  }, testInfo) => {
    await signInAsSyntheticOwner(context, testInfo.testId);
    await page.setViewportSize({ width: 320, height: 800 });

    const listResponsePromise = page.waitForResponse((response) =>
      response.url().includes("/api/admin/knowledge/documents?limit=20"),
    );
    const pageResponse = await page.goto(`/${copy.locale}/admin`);
    await expect(page.getByRole("heading", { name: copy.heading })).toBeVisible();
    await expect(page.getByRole("link", { name: copy.title })).toBeVisible();
    await expectPrivatePage(page, pageResponse);
    expect((await listResponsePromise).headers()["cache-control"]).toContain("no-store");
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);

    await page.getByRole("link", { name: copy.title }).click();
    await expect(page).toHaveURL(
      new RegExp(
        `/${copy.locale}/admin/documents/a7fd73f0-98d9-4ad9-9ab6-f57909af051e/revisions/98c61a1c-c78d-4262-95cd-5cab839b28d3`,
      ),
    );
    await expect(page.getByRole("heading", { name: copy.title, level: 2 })).toBeVisible();
    await expectPrivatePage(page, await page.reload());
    const content = page.getByLabel(copy.contentLabel);
    await expect(content).toContainText("<script>synthetic</script>");
    await expect(content.locator("script")).toHaveCount(0);
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);

    await confirmWithKeyboard(page, copy.publish, copy.confirmPublish, copy.confirmPublishButton);
    await expect(page.getByText(copy.published)).toBeVisible();

    await expect(page.getByRole("button", { name: copy.publish })).toHaveCount(0);
    await expect(page.getByRole("button", { name: copy.reindex })).toBeEnabled();
    await page.getByRole("link", { name: copy.uploadRevision }).click();
    await expect(page).toHaveURL(
      new RegExp(
        `/${copy.locale}/admin/documents/new\\?documentId=a7fd73f0-98d9-4ad9-9ab6-f57909af051e`,
      ),
    );
    await expect(page.getByRole("heading", { name: copy.uploadRevision })).toBeVisible();
    await expect(page.getByLabel(copy.fileLabel)).toBeVisible();
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);
    await page.goBack();
    await expect(page.getByRole("button", { name: copy.reindex })).toBeEnabled();
    await page
      .getByRole("link", {
        name: copy.locale === "es" ? "Volver a todos los documentos" : "Back to all documents",
      })
      .click();
    await expect(page).toHaveURL(new RegExp(`/${copy.locale}/admin$`));
    await page.getByRole("link", { name: copy.title }).click();
    await page.getByRole("button", { name: copy.reindex }).click();
    await expect(page.getByText(copy.staged)).toBeVisible();
    await page.getByRole("link", { name: copy.reviewStaged }).click();
    await expect(page).toHaveURL(
      new RegExp(
        `/${copy.locale}/admin/documents/a7fd73f0-98d9-4ad9-9ab6-f57909af051e/revisions/d1f6cfc0-e4db-48ad-b46c-40ee0d1e6403`,
      ),
    );
    await expect(page.getByRole("heading", { name: copy.title, level: 2 })).toBeVisible();
    await expectPrivatePage(page, await page.reload());
    await expect(page.getByText(copy.approvalPending)).toBeVisible();
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);

    const publishedReviewResponse = await page.goto(
      `/${copy.locale}/admin/documents/a7fd73f0-98d9-4ad9-9ab6-f57909af051e/revisions/98c61a1c-c78d-4262-95cd-5cab839b28d3`,
    );
    await expectPrivatePage(page, publishedReviewResponse);
    await confirmWithKeyboard(page, copy.retract, copy.confirmRetraction, copy.confirmRetraction);
    await expect(page.getByText(copy.retracted)).toBeVisible();

    const importResponse = await page.goto(`/${copy.locale}/admin/documents/new`);
    await expectPrivatePage(page, importResponse);
    await expect(page.getByRole("heading", { name: copy.importHeading })).toBeVisible();
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);
    await page.getByLabel(copy.titleLabel).fill("Synthetic imported document");
    await page.getByLabel(copy.fileLabel).setInputFiles({
      name: "synthetic.md",
      mimeType: "text/markdown",
      buffer: Buffer.from("# Synthetic import"),
    });
    await page.getByRole("button", { name: copy.importButton }).click();
    await expect(page).toHaveURL(/79e02e40-733c-e9a7-0f6f-6f67d2b7114f/);
    await expect(page.getByRole("heading", { name: copy.importedTitle })).toBeVisible();
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);
  });
}

for (const copy of locales) {
  test(`fresh authenticator code unlocks the private frontend (${copy.locale})`, async ({
    context,
    page,
  }) => {
    await context.addCookies([
      {
        name: "portfolio.admin.mfa",
        value: "synthetic-admin-mfa",
        url: "http://127.0.0.1:3000/api/admin/auth/mfa",
        httpOnly: true,
        sameSite: "Lax",
      },
    ]);
    await page.setViewportSize({ width: 320, height: 800 });
    await page.goto(`/${copy.locale}/admin/mfa`);
    const code = page.getByLabel(
      copy.locale === "es" ? "Código de autenticación" : "Authentication code",
    );
    await expect(code).toBeEnabled();
    await code.fill("012345");
    await expect(code).toHaveValue("012345");
    await page
      .getByRole("button", { name: copy.locale === "es" ? "Verificar código" : "Verify code" })
      .click();
    await expect(page).toHaveURL(new RegExp(`/${copy.locale}/admin$`));
    await expect(page.getByRole("heading", { name: copy.heading })).toBeVisible();
    expect(await scanAccessibility(page)).toEqual([]);
    await expectNoHorizontalOverflow(page);
  });
}

for (const copy of locales) {
  test(`unauthenticated admin access redirects safely (${copy.locale})`, async ({ page }) => {
    const response = await page.goto(`/${copy.locale}/admin`);
    await expect(page).toHaveURL(new RegExp(`/${copy.locale}/admin/login\\?error=expired`));
    await expect(page.getByRole("heading", { name: copy.loginHeading })).toBeVisible();
    await expect(page.getByText(copy.expiredSession)).toBeVisible();
    await expect(page.getByRole("link", { name: /github/i })).toHaveAttribute(
      "href",
      `http://127.0.0.1:5080/api/admin/auth/github?locale=${copy.locale}`,
    );
    await expect(page.getByText("Synthetic owner handbook")).toHaveCount(0);
    await expectPrivatePage(page, response);
  });
}

test("hosted admin routes reach the same-origin proxy", async ({ request }) => {
  // Hosted credentials are intentionally absent in the loopback test server.
  const paths = [
    "/api/admin/auth/github?locale=es",
    "/api/admin/auth/github?locale=en",
    "/api/admin/auth/session",
    "/api/admin/knowledge/documents?limit=20",
    "/signin-github",
  ];

  for (const path of paths) {
    const response = await request.get(path, { maxRedirects: 0 });
    expect(response.status(), path).toBe(503);
    expect(response.headers()["location"], path).toBeUndefined();
    expect(await response.json()).toMatchObject({ code: "admin_unavailable" });
  }
});

async function signInAsSyntheticOwner(
  context: import("@playwright/test").BrowserContext,
  testId: string,
) {
  const safeTestId = testId.replace(/[^A-Za-z0-9_-]/g, "-");
  await context.addCookies([
    {
      name: "portfolio.admin.session",
      value: `synthetic-admin-session-${safeTestId}`,
      url: "http://127.0.0.1:3000",
      httpOnly: true,
      sameSite: "Lax",
    },
  ]);
}

async function confirmWithKeyboard(
  page: import("@playwright/test").Page,
  triggerName: string,
  confirmationName: string,
  confirmationButtonName: string,
) {
  const trigger = page.getByRole("button", { name: triggerName });
  await trigger.focus();
  await page.keyboard.press("Enter");

  const dialog = page.getByRole("alertdialog", { name: confirmationName });
  const cancel = dialog.getByRole("button", {
    name: page.url().includes("/es/") ? "Cancelar" : "Cancel",
  });
  const confirm = dialog.getByRole("button", { name: confirmationButtonName });
  await expect(cancel).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(confirm).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(cancel).toBeFocused();
  await page.keyboard.press("Shift+Tab");
  await expect(confirm).toBeFocused();
  await page.keyboard.press("Enter");
  await expect(dialog).toHaveCount(0);
}

async function expectNoHorizontalOverflow(page: import("@playwright/test").Page) {
  const dimensions = await page.evaluate(() => ({
    clientWidth: document.documentElement.clientWidth,
    scrollWidth: document.documentElement.scrollWidth,
  }));
  expect(dimensions.scrollWidth).toBeLessThanOrEqual(dimensions.clientWidth);
}

async function expectPrivatePage(
  page: import("@playwright/test").Page,
  response: import("@playwright/test").Response | null,
) {
  expect(response?.headers()["cache-control"]).toContain("no-store");
  await expect(page.locator('meta[name="robots"]')).toHaveAttribute("content", /noindex/);
}
