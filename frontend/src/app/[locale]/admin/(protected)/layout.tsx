import { headers } from "next/headers";
import { notFound, redirect } from "next/navigation";
import type { ReactNode } from "react";
import { AdminShell } from "../../../../features/admin/admin-shell";
import { adminSessionSchema } from "../../../../features/admin/admin-session";
import { AdminUnavailable } from "../../../../features/admin/admin-unavailable";
import { isLocale } from "../../../../localization/messages";

export const dynamic = "force-dynamic";

export default async function ProtectedAdminLayout({
  children,
  params,
}: {
  children: ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  if (!isLocale(locale)) notFound();

  const apiBaseUrl = getApiBaseUrl(process.env.PORTFOLIO_API_URL);
  if (!apiBaseUrl) return <AdminUnavailable locale={locale} />;

  const cookie = (await headers()).get("cookie");
  let response: Response;
  try {
    response = await fetch(new URL("/api/admin/auth/session", apiBaseUrl), {
      headers: cookie ? { cookie } : undefined,
      cache: "no-store",
      redirect: "manual",
    });
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return <AdminUnavailable locale={locale} />;
  }

  if (response.status === 401) redirect(`/${locale}/admin/login?error=expired`);
  if (response.status === 403) redirect(`/${locale}/admin/login?error=denied`);
  if (!response.ok) return <AdminUnavailable locale={locale} />;

  let body: unknown;
  try {
    body = await response.json();
  } catch (error: unknown) {
    if (!(error instanceof SyntaxError)) throw error;
    return <AdminUnavailable locale={locale} />;
  }
  const session = adminSessionSchema.safeParse(body);
  if (!session.success) return <AdminUnavailable locale={locale} />;

  return (
    <AdminShell locale={locale} displayName={session.data.displayName} apiBaseUrl={apiBaseUrl}>
      {children}
    </AdminShell>
  );
}

function getApiBaseUrl(value: string | undefined): string | null {
  if (!value) return null;

  try {
    const url = new URL(value);
    if ((url.protocol !== "http:" && url.protocol !== "https:") || url.username || url.password) {
      return null;
    }

    return url.origin;
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return null;
  }
}
