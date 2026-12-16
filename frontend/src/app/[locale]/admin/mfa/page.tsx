import { notFound } from "next/navigation";
import { AdminMfa } from "../../../../features/admin/admin-mfa";
import { getAdminBrowserOrigin } from "../../../../features/admin/admin-origin";
import { isLocale } from "../../../../localization/messages";

export const dynamic = "force-dynamic";

export default async function AdminMfaPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  if (!isLocale(locale)) notFound();

  const adminOrigin = getAdminBrowserOrigin(
    process.env.PORTFOLIO_ADMIN_ORIGIN,
    process.env.PORTFOLIO_API_URL,
  );
  return <AdminMfa locale={locale} apiBaseUrl={adminOrigin} />;
}
