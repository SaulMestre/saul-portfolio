"use client";

import { useEffect, useState } from "react";
import type { ReactNode } from "react";
import { useRouter } from "next/navigation";
import { messages, type Locale } from "../../localization/messages";
import { adminSessionSchema } from "./admin-session";
import { AdminSessionProvider } from "./admin-session-context";

type AdminShellProps = {
  locale: Locale;
  displayName: string;
  apiBaseUrl: string;
  children?: ReactNode;
};

export function AdminShell({ locale, displayName, apiBaseUrl, children }: AdminShellProps) {
  const copy = messages[locale];
  const router = useRouter();
  const [requestToken, setRequestToken] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [isSigningOut, setIsSigningOut] = useState(false);
  const [message, setMessage] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    void fetch(new URL("/api/admin/auth/session", apiBaseUrl), {
      cache: "no-store",
      credentials: "include",
    })
      .then(async (response) => {
        if (response.status === 401 || response.status === 403) {
          router.replace(`/${locale}/admin/login?error=expired`);
          return null;
        }

        if (!response.ok) return null;
        const session = adminSessionSchema.safeParse(await response.json());
        return session.success ? session.data.requestToken : null;
      })
      .then((token) => {
        if (!active) return;
        setRequestToken(token);
        if (!token) setMessage(copy.adminSessionUnavailable);
      })
      .catch((error: unknown) => {
        if (!(error instanceof TypeError)) throw error;
        if (active) setMessage(copy.adminSessionUnavailable);
      })
      .finally(() => {
        if (active) setIsLoading(false);
      });

    return () => {
      active = false;
    };
  }, [apiBaseUrl, copy.adminSessionUnavailable, locale, router]);

  async function signOut() {
    if (!requestToken || isSigningOut) return;
    setIsSigningOut(true);
    setMessage(null);

    try {
      const response = await fetch(new URL("/api/admin/auth/logout", apiBaseUrl), {
        method: "POST",
        credentials: "include",
        cache: "no-store",
        headers: { "X-CSRF-TOKEN": requestToken },
      });
      if (response.status === 204) {
        router.replace(`/${locale}/admin/login`);
        return;
      }

      if (response.status === 401 || response.status === 403) {
        router.replace(`/${locale}/admin/login?error=expired`);
        return;
      }

      setMessage(copy.adminLogoutFailed);
    } catch (error: unknown) {
      if (!(error instanceof TypeError)) throw error;
      setMessage(copy.adminLogoutFailed);
    } finally {
      setIsSigningOut(false);
    }
  }

  return (
    <AdminSessionProvider value={{ apiBaseUrl, locale, requestToken }}>
      <main className="mx-auto w-full max-w-3xl space-y-8 px-6 py-12">
        <header className="flex flex-wrap items-start justify-between gap-6 border-b border-divider pb-6">
          <div>
            <h1 className="text-3xl font-bold">{copy.adminWorkspaceHeading}</h1>
            <p className="mt-2">
              {copy.adminSignedInAs} <span className="font-semibold">{displayName}</span>
            </p>
          </div>
          <button
            className="ui-action"
            data-variant="outline"
            disabled={isLoading || isSigningOut || !requestToken}
            onClick={() => void signOut()}
            type="button"
          >
            {isSigningOut ? copy.adminLoggingOut : copy.adminLogout}
          </button>
        </header>
        {message ? <p role="status">{message}</p> : null}
        <p role="status" aria-live="polite">
          {isLoading ? copy.adminSessionChecking : ""}
        </p>
        {children}
      </main>
    </AdminSessionProvider>
  );
}
