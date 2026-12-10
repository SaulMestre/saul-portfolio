"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { messages } from "../../localization/messages";
import { adminKnowledgeRevisionSchema } from "./admin-knowledge";
import { useAdminSession } from "./admin-session-context";
import { AdminDocumentActions } from "./admin-document-actions";

type ReviewState =
  | { kind: "loading" }
  | { kind: "loaded"; revision: ReturnType<typeof adminKnowledgeRevisionSchema.parse> }
  | { kind: "not-found" }
  | { kind: "unavailable" }
  | { kind: "failed" };

export function AdminRevisionReview({
  documentId,
  revisionId,
}: {
  documentId: string;
  revisionId: string;
}) {
  const { apiBaseUrl, locale } = useAdminSession();
  const copy = messages[locale];
  const router = useRouter();
  const resourceKey = `${documentId}:${revisionId}`;
  const [loadedState, setLoadedState] = useState<{ key: string; state: ReviewState }>({
    key: "",
    state: { kind: "loading" },
  });
  const state = loadedState.key === resourceKey ? loadedState.state : { kind: "loading" as const };

  useEffect(() => {
    const controller = new AbortController();
    let active = true;

    const loadRevision = async (): Promise<ReviewState | null> => {
      const response = await fetch(
        new URL(`/api/admin/knowledge/documents/${documentId}/revisions/${revisionId}`, apiBaseUrl),
        {
          cache: "no-store",
          credentials: "include",
          signal: controller.signal,
        },
      );
      if (response.status === 401) {
        router.replace(`/${locale}/admin/login?error=expired`);
        return null;
      }
      if (response.status === 404) return { kind: "not-found" };
      if (response.status === 503) return { kind: "unavailable" };
      if (!response.ok) return { kind: "failed" };

      const revision = adminKnowledgeRevisionSchema.safeParse(await response.json());
      return revision.success
        ? { kind: "loaded", revision: revision.data }
        : { kind: "unavailable" };
    };

    void loadRevision()
      .then((result) => {
        if (active && result) setLoadedState({ key: resourceKey, state: result });
      })
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === "AbortError") return;
        if (!(error instanceof TypeError) && !(error instanceof SyntaxError)) throw error;
        if (active) {
          setLoadedState({
            key: resourceKey,
            state: error instanceof TypeError ? { kind: "unavailable" } : { kind: "failed" },
          });
        }
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [apiBaseUrl, documentId, locale, resourceKey, revisionId, router]);

  if (state.kind === "loading") {
    return <p role="status">{copy.adminSessionChecking}</p>;
  }
  if (state.kind === "not-found") {
    return <p role="alert">{copy.adminRevisionNotFound}</p>;
  }
  if (state.kind === "unavailable") {
    return <p role="alert">{copy.adminReviewUnavailable}</p>;
  }
  if (state.kind === "failed") {
    return <p role="alert">{copy.adminReviewFailed}</p>;
  }

  const { revision } = state;
  const createdAt = new Intl.DateTimeFormat(locale, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(revision.createdAt));

  return (
    <section aria-labelledby="admin-review-heading" className="space-y-6">
      <h2 id="admin-review-heading" className="text-2xl font-semibold">
        {revision.title}
      </h2>
      <dl className="grid gap-3 sm:grid-cols-2">
        <div>
          <dt className="font-medium">{copy.adminRevisionCreated}</dt>
          <dd>{createdAt}</dd>
        </div>
        <div>
          <dt className="font-medium">{copy.adminRevisionNumber}</dt>
          <dd>{revision.revisionNumber}</dd>
        </div>
        <div>
          <dt className="font-medium">{copy.languageLabel}</dt>
          <dd>{revision.locale}</dd>
        </div>
        <div>
          <dt className="font-medium">{copy.adminRevisionApproved}</dt>
          <dd>
            {revision.approvedAt
              ? formatDate(revision.approvedAt, locale)
              : copy.adminRevisionNotApproved}
          </dd>
        </div>
        <div>
          <dt className="font-medium">{copy.adminRevisionIndexed}</dt>
          <dd>
            {revision.indexedAt
              ? formatDate(revision.indexedAt, locale)
              : copy.adminRevisionNotIndexed}
          </dd>
        </div>
        <div>
          <dt className="font-medium">{copy.adminSourceReference}</dt>
          <dd className="break-all">{revision.sourceReference}</dd>
        </div>
        <div>
          <dt className="font-medium">{copy.adminRevisionPublished}</dt>
          <dd>
            {revision.isPublished ? copy.adminRevisionPublished : copy.adminRevisionNotPublished}
          </dd>
        </div>
      </dl>
      <AdminDocumentActions
        approvedAt={revision.approvedAt}
        documentId={revision.documentId}
        isPublished={revision.isPublished}
        revisionId={revision.revisionId}
      />
      <div className="space-y-2">
        <h3 className="text-lg font-semibold">{copy.adminDocumentContent}</h3>
        <pre
          aria-label={copy.adminDocumentContent}
          className="max-h-[60vh] overflow-auto whitespace-pre-wrap break-words rounded border border-divider p-4"
        >
          {revision.content}
        </pre>
      </div>
    </section>
  );
}

function formatDate(value: string, locale: string): string {
  return new Intl.DateTimeFormat(locale, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}
