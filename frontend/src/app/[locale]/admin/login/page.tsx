import { notFound } from "next/navigation";
import { AdminLogin } from "../../../../features/admin/admin-login";
import { getAdminBrowserOrigin } from "../../../../features/admin/admin-origin";
import { isLocale } from "../../../../localization/messages";

export const dynamic = "force-dynamic";

type AdminLoginPageProps = {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ error?: string | string[] }>;
};

export default async function AdminLoginPage({ params, searchParams }: AdminLoginPageProps) {
  const [{ locale }, query] = await Promise.all([params, searchParams]);
  if (!isLocale(locale)) notFound();

  const adminOrigin = getAdminBrowserOrigin(
    process.env.PORTFOLIO_ADMIN_ORIGIN,
    process.env.PORTFOLIO_API_URL,
  );
  const authStartUrl = adminOrigin
    ? new URL(`/api/admin/auth/github?locale=${locale}`, adminOrigin).toString()
    : null;
  const error = Array.isArray(query.error) ? query.error[0] : query.error;
  return <AdminLogin locale={locale} authStartUrl={authStartUrl} error={error} />;
}
