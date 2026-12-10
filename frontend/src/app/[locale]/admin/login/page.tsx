import { notFound } from "next/navigation";
import { AdminLogin } from "../../../../features/admin/admin-login";
import { isLocale } from "../../../../localization/messages";

export const dynamic = "force-dynamic";

type AdminLoginPageProps = {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ error?: string | string[] }>;
};

export default async function AdminLoginPage({ params, searchParams }: AdminLoginPageProps) {
  const [{ locale }, query] = await Promise.all([params, searchParams]);
  if (!isLocale(locale)) notFound();

  const authStartUrl = createAuthStartUrl(process.env.PORTFOLIO_API_URL, locale);
  const error = Array.isArray(query.error) ? query.error[0] : query.error;
  return <AdminLogin locale={locale} authStartUrl={authStartUrl} error={error} />;
}

function createAuthStartUrl(apiBaseUrl: string | undefined, locale: string): string | null {
  if (!apiBaseUrl) return null;

  try {
    const apiUrl = new URL(apiBaseUrl);
    if (
      (apiUrl.protocol !== "http:" && apiUrl.protocol !== "https:") ||
      apiUrl.username ||
      apiUrl.password
    ) {
      return null;
    }

    apiUrl.pathname = "/api/admin/auth/github";
    apiUrl.search = new URLSearchParams({ locale }).toString();
    apiUrl.hash = "";
    return apiUrl.toString();
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return null;
  }
}
