"use client";

import { useEffect, useRef, useState } from "react";
import type { KeyboardEvent, MouseEvent } from "react";
import Link from "next/link";
import { createPortal } from "react-dom";
import { useRouter } from "next/navigation";
import { messages } from "../../localization/messages";
import { adminKnowledgeLifecycleSchema, adminProblemSchema } from "./admin-knowledge";
import { useAdminSession } from "./admin-session-context";

type LifecycleAction = "publish" | "reindex" | "retract";

export function AdminDocumentActions({
  approvedAt,
  documentId,
  isPublished,
  revisionId,
  onRevisionChanged,
  refreshing = false,
}: {
  approvedAt: string | null;
  documentId: string;
  isPublished: boolean;
  revisionId: string;
  onRevisionChanged: () => void;
  refreshing?: boolean;
}) {
  const { apiBaseUrl, locale, requestToken } = useAdminSession();
  const copy = messages[locale];
  const router = useRouter();
  const requestKeys = useRef<Partial<Record<LifecycleAction, string>>>({});
  const pendingActionRef = useRef<LifecycleAction | null>(null);
  const triggerRef = useRef<HTMLButtonElement | null>(null);
  const cancelRef = useRef<HTMLButtonElement | null>(null);
  const [confirmation, setConfirmation] = useState<"publish" | "retract" | null>(null);
  const [pendingAction, setPendingAction] = useState<LifecycleAction | null>(null);
  const [resultMessage, setResultMessage] = useState<{
    kind: "success" | "error";
    text: string;
  } | null>(null);
  const [stagedRevisionId, setStagedRevisionId] = useState<string | null>(null);

  useEffect(() => {
    if (confirmation) cancelRef.current?.focus();
  }, [confirmation]);

  function openConfirmation(action: "publish" | "retract", event: MouseEvent<HTMLButtonElement>) {
    triggerRef.current = event.currentTarget;
    setResultMessage(null);
    setConfirmation(action);
  }

  function closeConfirmation() {
    setConfirmation(null);
    triggerRef.current?.focus();
  }

  function handleDialogKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === "Escape") {
      event.preventDefault();
      closeConfirmation();
      return;
    }

    if (event.key !== "Tab") return;
    const buttons =
      event.currentTarget.querySelectorAll<HTMLButtonElement>("button:not(:disabled)");
    const first = buttons.item(0);
    const last = buttons.item(buttons.length - 1);
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last?.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first?.focus();
    }
  }

  async function submit(action: LifecycleAction) {
    if (!requestToken || pendingActionRef.current || refreshing) return;
    pendingActionRef.current = action;
    setPendingAction(action);
    setResultMessage(null);
    setStagedRevisionId(null);
    if (confirmation) setConfirmation(null);

    const requestKey = (requestKeys.current[action] ??= crypto.randomUUID());
    const path =
      action === "retract"
        ? `/api/admin/knowledge/documents/${documentId}/retract`
        : `/api/admin/knowledge/documents/${documentId}/revisions/${revisionId}/${action}`;

    try {
      const response = await fetch(new URL(path, apiBaseUrl), {
        method: "POST",
        credentials: "include",
        cache: "no-store",
        headers: {
          "X-CSRF-TOKEN": requestToken,
          "Idempotency-Key": requestKey,
        },
      });

      if (response.status === 401) {
        router.replace(`/${locale}/admin/login?error=expired`);
        return;
      }

      if (!response.ok) {
        const problem = adminProblemSchema.safeParse(await response.json());
        setResultMessage({
          kind: "error",
          text: problem.success ? errorMessage(problem.data.code, copy) : copy.adminLifecycleFailed,
        });
        return;
      }

      const result = adminKnowledgeLifecycleSchema.safeParse(await response.json());
      const expectedCode = {
        publish: "published",
        reindex: "reindex_staged",
        retract: "retracted",
      }[action];
      if (
        !result.success ||
        result.data.code !== expectedCode ||
        result.data.documentId !== documentId
      ) {
        setResultMessage({ kind: "error", text: copy.adminLifecycleUnavailable });
        return;
      }

      if (action === "reindex") {
        const replacementRevisionId = result.data.revisionId;
        if (!replacementRevisionId) {
          setResultMessage({ kind: "error", text: copy.adminLifecycleUnavailable });
          return;
        }

        delete requestKeys.current[action];
        setStagedRevisionId(replacementRevisionId);
        setResultMessage({ kind: "success", text: copy.adminReindexStaged });
      } else {
        delete requestKeys.current[action];
        setResultMessage({
          kind: "success",
          text: action === "publish" ? copy.adminPublishedResult : copy.adminRetractedResult,
        });
        onRevisionChanged();
      }
    } catch (error: unknown) {
      if (!(error instanceof TypeError) && !(error instanceof SyntaxError)) throw error;
      setResultMessage({
        kind: "error",
        text:
          error instanceof TypeError ? copy.adminLifecycleUnavailable : copy.adminLifecycleFailed,
      });
    } finally {
      pendingActionRef.current = null;
      setPendingAction(null);
      if (confirmation) triggerRef.current?.focus();
    }
  }

  const disabled = pendingAction !== null || refreshing || !requestToken;

  return (
    <section aria-label={copy.adminLifecycleActions} className="ui-card space-y-4">
      <h3 className="text-lg font-semibold">{copy.adminLifecycleActions}</h3>
      <div className="flex flex-wrap gap-3">
        <Link
          className="ui-action"
          data-variant="secondary"
          href={`/${locale}/admin/documents/new?documentId=${documentId}`}
        >
          {copy.adminUploadRevision}
        </Link>
        {!isPublished ? (
          <button
            className="ui-action"
            data-variant="primary"
            disabled={disabled}
            onClick={(event) => openConfirmation("publish", event)}
            type="button"
          >
            {pendingAction === "publish" ? copy.adminPublishingRevision : copy.adminPublishRevision}
          </button>
        ) : null}
        {approvedAt ? (
          <button
            className="ui-action"
            data-variant="secondary"
            disabled={disabled || stagedRevisionId !== null}
            onClick={() => void submit("reindex")}
            type="button"
          >
            {pendingAction === "reindex" ? copy.adminReindexingRevision : copy.adminReindexRevision}
          </button>
        ) : null}
        {isPublished ? (
          <button
            className="ui-action"
            data-variant="outline"
            disabled={disabled}
            onClick={(event) => openConfirmation("retract", event)}
            type="button"
          >
            {pendingAction === "retract" ? copy.adminRetractingDocument : copy.adminRetractDocument}
          </button>
        ) : null}
      </div>
      {resultMessage ? (
        <p
          className="rounded-lg border border-divider bg-surface-muted p-3 font-medium"
          role={resultMessage.kind === "success" ? "status" : "alert"}
        >
          {resultMessage.text}
        </p>
      ) : null}
      {stagedRevisionId ? (
        <Link
          className="ui-action"
          data-variant="primary"
          href={`/${locale}/admin/documents/${documentId}/revisions/${stagedRevisionId}`}
        >
          {copy.adminReviewStagedDraft}
        </Link>
      ) : null}
      {confirmation
        ? createPortal(
            <div
              aria-labelledby="admin-lifecycle-confirmation-title"
              aria-modal="true"
              className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-black/70 p-4"
              onKeyDown={handleDialogKeyDown}
              role="alertdialog"
            >
              <div className="w-full max-w-lg space-y-4 rounded-lg border border-divider bg-surface p-6 text-ink shadow-xl">
                <h2 className="text-xl font-semibold" id="admin-lifecycle-confirmation-title">
                  {confirmation === "publish"
                    ? copy.adminConfirmPublish
                    : copy.adminConfirmRetraction}
                </h2>
                <p>
                  {confirmation === "publish"
                    ? copy.adminPublishConfirmationText
                    : copy.adminRetractConfirmationText}
                </p>
                <div className="flex flex-wrap justify-end gap-3">
                  <button
                    className="ui-action"
                    data-variant="secondary"
                    disabled={pendingAction !== null}
                    onClick={closeConfirmation}
                    ref={cancelRef}
                    type="button"
                  >
                    {copy.adminCancel}
                  </button>
                  <button
                    className="ui-action"
                    data-variant={confirmation === "publish" ? "primary" : "destructive"}
                    disabled={disabled}
                    onClick={() => void submit(confirmation)}
                    type="button"
                  >
                    {confirmation === "publish"
                      ? copy.adminConfirmPublishAction
                      : copy.adminConfirmRetractionAction}
                  </button>
                </div>
              </div>
            </div>,
            document.body,
          )
        : null}
    </section>
  );
}

function errorMessage(code: string, copy: (typeof messages)["en"]): string {
  switch (code) {
    case "approval_rejected":
      return copy.adminApprovalRejected;
    case "indexing_rejected":
      return copy.adminIndexingRejected;
    case "publication_rejected":
      return copy.adminPublicationRejected;
    case "project_id_conflict":
      return copy.adminProjectIdConflict;
    case "revision_not_approved":
      return copy.adminReindexNeedsApproval;
    case "document_not_found":
      return copy.adminDocumentNotFound;
    case "revision_not_found":
      return copy.adminRevisionNotFound;
    case "operation_conflict":
    case "idempotency_conflict":
      return copy.adminOperationConflict;
    case "operation_in_progress":
      return copy.adminOperationInProgress;
    case "admin_unavailable":
    case "admin_configuration_incomplete":
      return copy.adminLifecycleUnavailable;
    default:
      return copy.adminLifecycleFailed;
  }
}
