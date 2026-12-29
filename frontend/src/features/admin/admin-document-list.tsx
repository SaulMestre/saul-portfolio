"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { z } from "zod";
import {
  adminKnowledgeDocumentListSchema,
  adminKnowledgeDocumentSummarySchema,
} from "./admin-knowledge";
import { messages } from "../../localization/messages";
import { useAdminSession } from "./admin-session-context";

type DocumentSummary = z.infer<typeof adminKnowledgeDocumentSummarySchema>;
type ListState =
  | { kind: "loading" }
  | {
      kind: "loaded";
      cursor: string | null;
      items: DocumentSummary[];
      nextCursor: string | null;
      previousCursor: string | null;
    }
  | { kind: "unavailable"; cursor: string | null }
  | { kind: "unauthorized"; cursor: string | null }
  | { kind: "rateLimited"; cursor: string | null }
  | { kind: "failed"; cursor: string | null };

export function AdminDocumentList({ cursor }: { cursor: string | null }) {
  const { apiBaseUrl, locale, requestToken } = useAdminSession();
  const copy = messages[locale];
  const router = useRouter();
  const [state, setState] = useState<ListState>({ kind: "loading" });
  const [retry, setRetry] = useState(0);

  useEffect(() => {
    if (!requestToken) return;

    const controller = new AbortController();
    let active = true;
    const url = new URL("/api/admin/knowledge/documents", apiBaseUrl);
    url.searchParams.set("limit", "20");
    if (cursor) url.searchParams.set("cursor", cursor);

    void fetch(url, {
      cache: "no-store",
      credentials: "include",
      signal: controller.signal,
    })
      .then(async (response) => {
        if (response.status === 401) {
          router.replace(`/${locale}/admin/login?error=expired`);
          if (active) setState({ kind: "unauthorized", cursor });
          return;
        }
        if (response.status === 403) {
          if (active) setState({ kind: "unauthorized", cursor });
          return;
        }
        if (response.status === 429) {
          if (active) setState({ kind: "rateLimited", cursor });
          return;
        }
        if (response.status === 503) {
          if (active) setState({ kind: "unavailable", cursor });
          return;
        }
        if (!response.ok) {
          if (active) setState({ kind: "failed", cursor });
          return;
        }

        const result = adminKnowledgeDocumentListSchema.safeParse(await response.json());
        if (!active) return;
        if (!result.success) {
          setState({ kind: "failed", cursor });
          return;
        }
        setState({ kind: "loaded", cursor, ...result.data });
      })
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === "AbortError") return;
        if (!(error instanceof TypeError) && !(error instanceof SyntaxError)) throw error;
        if (active) {
          setState({ kind: error instanceof TypeError ? "unavailable" : "failed", cursor });
        }
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [apiBaseUrl, cursor, locale, requestToken, retry, router]);

  if (!requestToken) {
    return <p role="alert">{copy.adminSessionUnavailable}</p>;
  }
  if (state.kind === "loading" || state.cursor !== cursor) {
    return <p role="status">{copy.adminDocumentsLoading}</p>;
  }
  if (state.kind === "unavailable") {
    return (
      <div role="alert" className="space-y-3">
        <p>{copy.adminDocumentsUnavailable}</p>
        <button
          className="ui-action"
          onClick={() => {
            setState({ kind: "loading" });
            setRetry((value) => value + 1);
          }}
          type="button"
        >
          {copy.adminRetry}
        </button>
      </div>
    );
  }
  if (state.kind === "unauthorized") {
    return <p role="alert">{copy.adminDocumentsUnauthorized}</p>;
  }
  if (state.kind === "rateLimited") {
    return <p role="alert">{copy.adminDocumentsRateLimited}</p>;
  }
  if (state.kind === "failed") {
    return (
      <div role="alert" className="space-y-3">
        <p>{copy.adminDocumentsFailed}</p>
        <button
          className="ui-action"
          onClick={() => {
            setState({ kind: "loading" });
            setRetry((value) => value + 1);
          }}
          type="button"
        >
          {copy.adminRetry}
        </button>
      </div>
    );
  }
  if (state.items.length === 0) {
    return <p role="status">{cursor ? copy.adminDocumentsEmptyPage : copy.adminDocumentsEmpty}</p>;
  }

  return (
    <section aria-labelledby="admin-documents-heading" className="space-y-5">
      <h3 id="admin-documents-heading" className="text-xl font-semibold">
        {copy.adminDocumentsHeading}
      </h3>
      <ul className="grid gap-3">
        {state.items.map((item) => (
          <li className="ui-card space-y-4" key={item.documentId}>
            <div className="flex flex-wrap items-center justify-between gap-3">
              <h4 className="text-xl font-semibold">
                <Link
                  className="ui-text-link"
                  href={`/${locale}/admin/documents/${item.documentId}/revisions/${item.latestRevisionId}`}
                >
                  {item.title}
                </Link>
              </h4>
              <span className="rounded-lg bg-surface-muted px-3 py-1 text-sm font-semibold">
                {publicationStatus(item.publicationStatus, copy)}
              </span>
            </div>
            <dl className="grid gap-4 text-sm sm:grid-cols-3">
              <div>
                <dt className="text-ink-muted">{copy.adminDocumentLocale}</dt>
                <dd className="font-medium">{item.locale}</dd>
              </div>
              <div>
                <dt className="text-ink-muted">{copy.adminLatestRevision}</dt>
                <dd className="font-medium">
                  {item.latestRevisionNumber} — {revisionState(item.latestRevisionState, copy)}
                </dd>
              </div>
              <div>
                <dt className="text-ink-muted">{copy.adminActiveRevision}</dt>
                <dd className="font-medium">
                  {item.activeRevisionNumber ?? copy.adminNoActiveRevision}
                </dd>
              </div>
            </dl>
          </li>
        ))}
      </ul>
      <nav
        aria-label={copy.adminDocumentsPagination}
        className="flex flex-wrap justify-between gap-3"
      >
        {state.previousCursor ? (
          <Link
            className="ui-action"
            href={`/${locale}/admin?cursor=${encodeURIComponent(state.previousCursor)}`}
          >
            {copy.adminDocumentsPrevious}
          </Link>
        ) : (
          <span />
        )}
        {state.nextCursor ? (
          <Link
            className="ui-action"
            href={`/${locale}/admin?cursor=${encodeURIComponent(state.nextCursor)}`}
          >
            {copy.adminDocumentsNext}
          </Link>
        ) : null}
      </nav>
    </section>
  );
}

function revisionState(
  status: DocumentSummary["latestRevisionState"],
  copy: (typeof messages)["en"],
): string {
  switch (status) {
    case "draft":
      return copy.adminRevisionStateDraft;
    case "approved":
      return copy.adminRevisionStateApproved;
    case "indexed":
      return copy.adminRevisionStateIndexed;
    case "published":
      return copy.adminRevisionStatePublished;
  }
}

function publicationStatus(
  status: DocumentSummary["publicationStatus"],
  copy: (typeof messages)["en"],
): string {
  switch (status) {
    case "not_published":
      return copy.adminPublicationNotPublished;
    case "published":
      return copy.adminPublicationPublished;
    case "retracted":
      return copy.adminPublicationRetracted;
  }
}
