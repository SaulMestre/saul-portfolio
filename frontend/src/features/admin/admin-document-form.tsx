"use client";

import { useRef, useState } from "react";
import type { FormEvent } from "react";
import { useRouter } from "next/navigation";
import { isLocale, messages } from "../../localization/messages";
import { adminKnowledgeImportSchema, adminProblemSchema } from "./admin-knowledge";
import { useAdminSession } from "./admin-session-context";

const maximumFileBytes = 256 * 1024;

export function AdminDocumentForm({ documentId }: { documentId?: string }) {
  const { apiBaseUrl, locale, requestToken } = useAdminSession();
  const copy = messages[locale];
  const router = useRouter();
  const idempotencyKey = useRef<string | null>(null);
  const [title, setTitle] = useState("");
  const [documentLocale, setDocumentLocale] = useState(locale);
  const [sourceReference, setSourceReference] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  function invalidateRequest() {
    idempotencyKey.current = null;
    setMessage(null);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setMessage(null);

    if (!title.trim() || title.length > 200) {
      setMessage(copy.adminInvalidTitle);
      return;
    }
    if (!isLocale(documentLocale)) {
      setMessage(copy.adminInvalidLocale);
      return;
    }
    if (sourceReference.length > 2000) {
      setMessage(copy.adminSourceTooLong);
      return;
    }
    if (!file) {
      setMessage(copy.adminFileRequired);
      return;
    }
    if (!/\.(md|txt)$/i.test(file.name)) {
      setMessage(copy.adminInvalidFileType);
      return;
    }
    if (file.size === 0) {
      setMessage(copy.adminInvalidDocument);
      return;
    }
    if (file.size > maximumFileBytes) {
      setMessage(copy.adminFileTooLarge);
      return;
    }
    if (!requestToken || isSubmitting) return;

    idempotencyKey.current ??= crypto.randomUUID();
    const body = new FormData();
    body.set("title", title);
    body.set("locale", documentLocale);
    if (sourceReference) body.set("sourceReference", sourceReference);
    if (documentId) body.set("documentId", documentId);
    body.set("file", file, file.name);
    setIsSubmitting(true);

    try {
      const response = await fetch(new URL("/api/admin/knowledge/documents", apiBaseUrl), {
        method: "POST",
        credentials: "include",
        cache: "no-store",
        headers: {
          "X-CSRF-TOKEN": requestToken,
          "Idempotency-Key": idempotencyKey.current,
        },
        body,
      });

      if (response.status === 401) {
        router.replace(`/${locale}/admin/login?error=expired`);
        return;
      }

      if (!response.ok) {
        const problem = adminProblemSchema.safeParse(await response.json());
        setMessage(
          problem.success ? errorMessage(problem.data.code, copy) : copy.adminImportFailed,
        );
        return;
      }

      const result = adminKnowledgeImportSchema.safeParse(await response.json());
      if (!result.success) {
        setMessage(copy.adminImportUnavailable);
        return;
      }

      idempotencyKey.current = null;
      router.push(
        `/${locale}/admin/documents/${result.data.documentId}/revisions/${result.data.revisionId}`,
      );
    } catch (error: unknown) {
      if (!(error instanceof TypeError) && !(error instanceof SyntaxError)) throw error;
      setMessage(error instanceof TypeError ? copy.adminImportUnavailable : copy.adminImportFailed);
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <section aria-labelledby="admin-upload-heading" className="space-y-6">
      <h2 id="admin-upload-heading" className="text-2xl font-semibold">
        {documentId ? copy.adminUploadRevision : copy.adminUploadHeading}
      </h2>
      {documentId ? <p className="text-ink-muted">{copy.adminUploadRevisionHint}</p> : null}
      <form className="space-y-5" onSubmit={(event) => void submit(event)}>
        <div className="space-y-2">
          <label className="block font-medium" htmlFor="admin-document-title">
            {copy.adminDocumentTitle}
          </label>
          <input
            autoComplete="off"
            className="w-full rounded border border-divider bg-background px-3 py-2"
            id="admin-document-title"
            maxLength={200}
            onChange={(event) => {
              invalidateRequest();
              setTitle(event.target.value);
            }}
            required
            value={title}
          />
        </div>
        <div className="space-y-2">
          <label className="block font-medium" htmlFor="admin-document-locale">
            {copy.languageLabel}
          </label>
          <select
            className="w-full rounded border border-divider bg-background px-3 py-2"
            id="admin-document-locale"
            onChange={(event) => {
              invalidateRequest();
              if (isLocale(event.target.value)) setDocumentLocale(event.target.value);
            }}
            value={documentLocale}
          >
            <option value="es">Español</option>
            <option value="en">English</option>
          </select>
        </div>
        <div className="space-y-2">
          <label className="block font-medium" htmlFor="admin-source-reference">
            {copy.adminSourceReference}
          </label>
          <input
            className="w-full rounded border border-divider bg-background px-3 py-2"
            id="admin-source-reference"
            maxLength={2000}
            onChange={(event) => {
              invalidateRequest();
              setSourceReference(event.target.value);
            }}
            value={sourceReference}
          />
        </div>
        <div className="space-y-2">
          <label className="block font-medium" htmlFor="admin-document-file">
            {copy.adminDocumentFile}
          </label>
          <input
            accept=".md,.txt,text/markdown,text/plain"
            className="block w-full"
            id="admin-document-file"
            onChange={(event) => {
              invalidateRequest();
              setFile(event.target.files?.[0] ?? null);
            }}
            required
            type="file"
          />
        </div>
        {message ? <p role="alert">{message}</p> : null}
        <button
          className="ui-action"
          data-variant="primary"
          disabled={isSubmitting || !requestToken}
          type="submit"
        >
          {isSubmitting
            ? copy.adminImportingDocument
            : documentId
              ? copy.adminUploadRevision
              : copy.adminImportDocument}
        </button>
      </form>
    </section>
  );
}

function errorMessage(code: string, copy: (typeof messages)["en"]): string {
  switch (code) {
    case "invalid_encoding":
      return copy.adminInvalidEncoding;
    case "invalid_project_metadata":
      return copy.adminInvalidProjectMetadata;
    case "invalid_document":
      return copy.adminInvalidDocument;
    case "request_too_large":
      return copy.adminFileTooLarge;
    case "idempotency_conflict":
    case "operation_conflict":
      return copy.adminIdempotencyConflict;
    case "admin_unavailable":
    case "admin_configuration_incomplete":
      return copy.adminImportUnavailable;
    default:
      return copy.adminImportFailed;
  }
}
