"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { z } from "zod";
import { messages, type Locale } from "../../localization/messages";

const challengeSchema = z.object({
  expiresAt: z.string().datetime({ offset: true }),
  requestToken: z.string().min(1),
});

const failureSchema = z.object({ code: z.string() });

type AdminMfaProps = {
  locale: Locale;
  apiBaseUrl: string | null;
};

type Message = "invalid" | "reused" | "locked" | "expired" | "unavailable" | null;

export function AdminMfa({ locale, apiBaseUrl }: AdminMfaProps) {
  const copy = messages[locale];
  const router = useRouter();
  const [code, setCode] = useState("");
  const [requestToken, setRequestToken] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(apiBaseUrl !== null);
  const [isVerifying, setIsVerifying] = useState(false);
  const [message, setMessage] = useState<Message>(apiBaseUrl ? null : "unavailable");

  useEffect(() => {
    let active = true;
    if (!apiBaseUrl) {
      return () => {
        active = false;
      };
    }

    void fetch(new URL("/api/admin/auth/mfa/challenge", apiBaseUrl), {
      cache: "no-store",
      credentials: "include",
    })
      .then(async (response) => {
        if (response.status === 401 || response.status === 403)
          return { error: "expired" as const };
        if (!response.ok) return { error: "unavailable" as const };
        const parsed = challengeSchema.safeParse(await response.json());
        return parsed.success
          ? { token: parsed.data.requestToken }
          : { error: "unavailable" as const };
      })
      .then((result) => {
        if (!active) return;
        if ("token" in result && typeof result.token === "string") setRequestToken(result.token);
        else setMessage(result.error ?? "unavailable");
      })
      .catch((error: unknown) => {
        if (!(error instanceof TypeError)) throw error;
        if (active) setMessage("unavailable");
      })
      .finally(() => {
        if (active) setIsLoading(false);
      });

    return () => {
      active = false;
    };
  }, [apiBaseUrl]);

  async function verify() {
    if (!apiBaseUrl || !requestToken || isVerifying) return;
    if (!/^\d{6}$/.test(code)) {
      setMessage("invalid");
      return;
    }

    setIsVerifying(true);
    setMessage(null);
    try {
      const response = await fetch(new URL("/api/admin/auth/mfa/verify", apiBaseUrl), {
        method: "POST",
        credentials: "include",
        cache: "no-store",
        headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": requestToken },
        body: JSON.stringify({ code }),
      });
      if (response.status === 204) {
        router.replace(`/${locale}/admin`);
        return;
      }

      const parsed = failureSchema.safeParse(await response.json().catch(() => null));
      setMessage(mapFailure(parsed.success ? parsed.data.code : null));
      if (response.status === 401 || response.status === 403) setRequestToken(null);
    } catch (error: unknown) {
      if (!(error instanceof TypeError)) throw error;
      setMessage("unavailable");
    } finally {
      setIsVerifying(false);
    }
  }

  const statusText = message ? messageText(copy, message) : isLoading ? copy.adminMfaChecking : "";
  const canRetrySignIn = message === "expired" || message === "unavailable";

  return (
    <main className="mx-auto w-full max-w-xl px-6 py-16">
      <section aria-labelledby="admin-mfa-heading" className="space-y-6">
        <h1 id="admin-mfa-heading" className="text-3xl font-bold">
          {copy.adminMfaHeading}
        </h1>
        <p>{copy.adminMfaDescription}</p>
        <form
          className="space-y-4"
          onSubmit={(event) => {
            event.preventDefault();
            void verify();
          }}
        >
          <label className="block space-y-2">
            <span>{copy.adminMfaCodeLabel}</span>
            <input
              autoComplete="one-time-code"
              autoFocus
              className="w-full rounded border border-divider bg-transparent px-3 py-2 text-2xl tracking-[0.3em]"
              disabled={isLoading || isVerifying || !requestToken}
              inputMode="numeric"
              maxLength={6}
              name="code"
              onChange={(event) =>
                setCode(event.currentTarget.value.replace(/\D/g, "").slice(0, 6))
              }
              pattern="[0-9]{6}"
              value={code}
            />
          </label>
          <button
            className="ui-action"
            data-variant="primary"
            disabled={isLoading || isVerifying || !requestToken}
            type="submit"
          >
            {isVerifying ? copy.adminMfaVerifying : copy.adminMfaSubmit}
          </button>
        </form>
        <p aria-live="polite" role="status">
          {statusText}
        </p>
        {canRetrySignIn ? (
          <a className="ui-action" data-variant="outline" href={`/${locale}/admin/login`}>
            {copy.adminMfaRetrySignIn}
          </a>
        ) : null}
      </section>
    </main>
  );
}

function mapFailure(code: string | null): Message {
  if (code === "mfa_code_reused") return "reused";
  if (code === "mfa_locked") return "locked";
  if (code === "mfa_challenge_expired" || code === "mfa_challenge_invalid") return "expired";
  if (code === "mfa_code_invalid") return "invalid";
  return "unavailable";
}

function messageText(copy: (typeof messages)[Locale], message: Exclude<Message, null>): string {
  return {
    invalid: copy.adminMfaInvalid,
    reused: copy.adminMfaReused,
    locked: copy.adminMfaLocked,
    expired: copy.adminMfaExpired,
    unavailable: copy.adminMfaUnavailable,
  }[message];
}
