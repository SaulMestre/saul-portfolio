import { messages, type Locale } from "../../localization/messages";

type AdminLoginProps = {
  locale: Locale;
  authStartUrl: string | null;
  error?: string;
};

export function AdminLogin({ locale, authStartUrl, error }: AdminLoginProps) {
  const copy = messages[locale];
  const errorMessage =
    error === "denied"
      ? copy.adminLoginDenied
      : error === "expired"
        ? copy.adminSessionExpired
        : error === "unavailable" || !authStartUrl
          ? copy.adminUnavailable
          : null;

  return (
    <main className="mx-auto w-full max-w-xl px-6 py-16">
      <section aria-labelledby="admin-login-heading" className="space-y-6">
        <h1 id="admin-login-heading" className="text-3xl font-bold">
          {copy.adminLoginHeading}
        </h1>
        <p>{copy.adminLoginDescription}</p>
        {errorMessage ? (
          <p role="status" className="rounded border border-divider p-4">
            {errorMessage}
          </p>
        ) : null}
        {authStartUrl && error !== "unavailable" ? (
          <a className="ui-action" data-variant="primary" href={authStartUrl}>
            {copy.adminSignIn}
          </a>
        ) : null}
      </section>
    </main>
  );
}
