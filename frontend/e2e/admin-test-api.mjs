import { createServer } from "node:http";

const host = "127.0.0.1";
const port = 5080;
const frontendOrigin = "http://127.0.0.1:3000";
const requestToken = "synthetic-admin-csrf-token";
const createdAt = "2026-12-07T12:30:00Z";
const contentHash = "a".repeat(64);
const sessions = new Map();
const initialDocumentId = "a7fd73f0-98d9-4ad9-9ab6-f57909af051e";
const initialRevisionId = "98c61a1c-c78d-4262-95cd-5cab839b28d3";
const stagedRevisionId = "d1f6cfc0-e4db-48ad-b46c-40ee0d1e6403";
const importedDocumentId = "79e02e40-733c-49a7-af6f-6f67d2b7114f";
const importedRevisionId = "b1ea3cd1-3ae9-425d-9a0a-4aeb9d5a430f";

const server = createServer(async (request, response) => {
  setHeaders(response);
  if (request.method === "OPTIONS") {
    response.writeHead(204).end();
    return;
  }

  const url = new URL(request.url ?? "/", `http://${host}:${port}`);
  if (url.pathname === "/health") {
    sendJson(response, 200, { status: "ok" });
    return;
  }

  if (url.pathname === "/api/portfolio/projects" && request.method === "GET") {
    const locale = url.searchParams.get("locale");
    if (locale !== "es" && locale !== "en") {
      sendJson(response, 400, { code: "unsupported_locale" });
      return;
    }
    const projects = [
      {
        id: "synthetic-project",
        title: locale === "es" ? "Proyecto de prueba" : "Test project",
        summary:
          locale === "es" ? "Contenido sintético para pruebas." : "Synthetic review content.",
        href: "https://example.com/portfolio-test",
      },
      {
        id: "synthetic-unlinked",
        title: locale === "es" ? "Proyecto sin enlace" : "Unlinked project",
        summary: locale === "es" ? "Segundo registro sintético." : "Second synthetic record.",
      },
    ];
    sendJson(response, 200, { locale, projects });
    return;
  }

  const sessionId = readSessionId(request.headers.cookie);
  if (url.pathname === "/api/admin/auth/session" && request.method === "GET") {
    sendJson(
      response,
      sessionId ? 200 : 401,
      sessionId
        ? { authenticated: true, displayName: "synthetic-owner", requestToken }
        : { code: "authentication_required" },
    );
    return;
  }

  const pendingMfa = /(?:^|;\s*)portfolio\.admin\.mfa=synthetic-admin-mfa(?:;|$)/.test(
    request.headers.cookie ?? "",
  );
  if (url.pathname === "/api/admin/auth/mfa/challenge" && request.method === "GET") {
    sendJson(
      response,
      pendingMfa ? 200 : 401,
      pendingMfa
        ? { expiresAt: "2026-12-10T18:05:00+00:00", requestToken }
        : { code: "mfa_challenge_invalid" },
    );
    return;
  }
  if (url.pathname === "/api/admin/auth/mfa/verify" && request.method === "POST") {
    const body = JSON.parse((await readBody(request)).toString("utf8") || "{}");
    if (
      !pendingMfa ||
      request.headers.origin !== frontendOrigin ||
      request.headers["x-csrf-token"] !== requestToken
    ) {
      sendJson(response, 403, { code: "csrf_rejected" });
      return;
    }
    if (body.code !== "012345") {
      sendJson(response, 400, { code: "mfa_code_invalid" });
      return;
    }
    response.setHeader(
      "Set-Cookie",
      "portfolio.admin.session=synthetic-admin-session-mfa; Path=/; HttpOnly; SameSite=Lax",
    );
    response.writeHead(204).end();
    return;
  }

  if (!sessionId) {
    sendJson(response, 401, { code: "authentication_required" });
    return;
  }

  const state = getSessionState(sessionId);
  if (url.pathname === "/api/admin/knowledge/documents" && request.method === "GET") {
    const items = [...state.documents.values()].map(toSummary);
    sendJson(response, 200, { items, nextCursor: null, previousCursor: null });
    return;
  }

  const revisionPath = url.pathname.match(
    /^\/api\/admin\/knowledge\/documents\/([0-9a-f-]+)\/revisions\/([0-9a-f-]+)$/,
  );
  if (revisionPath && request.method === "GET") {
    const document = state.documents.get(revisionPath[1]);
    const revision = document?.revisions.get(revisionPath[2]);
    if (!document || !revision) {
      sendJson(response, 404, { code: "revision_not_found" });
      return;
    }

    sendJson(response, 200, toReview(document, revision));
    return;
  }

  if (request.method === "POST" && !hasValidMutationHeaders(request)) {
    sendJson(response, 403, { code: "csrf_rejected" });
    return;
  }

  if (url.pathname === "/api/admin/knowledge/documents" && request.method === "POST") {
    const body = await readBody(request);
    if (body.length === 0 || body.length > 300 * 1024) {
      sendJson(response, 413, { code: "request_too_large" });
      return;
    }

    const document = createDocument(
      importedDocumentId,
      importedRevisionId,
      "Synthetic imported document",
      "en",
      "# Synthetic imported content\n<script>synthetic</script>",
    );
    state.documents.set(document.documentId, document);
    sendJson(response, 201, {
      documentId: document.documentId,
      revisionId: document.latestRevisionId,
      code: "imported",
    });
    return;
  }

  const lifecyclePath = url.pathname.match(
    /^\/api\/admin\/knowledge\/documents\/([0-9a-f-]+)\/revisions\/([0-9a-f-]+)\/(publish|reindex)$/,
  );
  if (lifecyclePath && request.method === "POST") {
    const document = state.documents.get(lifecyclePath[1]);
    const revision = document?.revisions.get(lifecyclePath[2]);
    if (!document || !revision) {
      sendJson(response, 404, { code: "revision_not_found" });
      return;
    }

    if (lifecyclePath[3] === "publish") {
      revision.approvedAt ??= createdAt;
      revision.indexedAt ??= createdAt;
      document.publishedRevisionId = revision.revisionId;
      document.retracted = false;
      sendJson(response, 200, {
        documentId: document.documentId,
        revisionId: revision.revisionId,
        code: "published",
      });
      return;
    }

    const staged = {
      ...revision,
      revisionId: stagedRevisionId,
      revisionNumber:
        Math.max(...[...document.revisions.values()].map((item) => item.revisionNumber)) + 1,
      approvedAt: null,
      indexedAt: null,
      isPublished: false,
    };
    document.revisions.set(staged.revisionId, staged);
    document.latestRevisionId = staged.revisionId;
    sendJson(response, 201, {
      documentId: document.documentId,
      revisionId: staged.revisionId,
      code: "reindex_staged",
    });
    return;
  }

  const retractPath = url.pathname.match(
    /^\/api\/admin\/knowledge\/documents\/([0-9a-f-]+)\/retract$/,
  );
  if (retractPath && request.method === "POST") {
    const document = state.documents.get(retractPath[1]);
    if (!document) {
      sendJson(response, 404, { code: "document_not_found" });
      return;
    }
    if (!document.publishedRevisionId) {
      sendJson(response, 409, { code: "operation_conflict" });
      return;
    }

    document.publishedRevisionId = null;
    document.retracted = true;
    sendJson(response, 200, {
      documentId: document.documentId,
      revisionId: null,
      code: "retracted",
    });
    return;
  }

  if (url.pathname === "/api/admin/auth/logout" && request.method === "POST") {
    sessions.delete(sessionId);
    response.writeHead(204).end();
    return;
  }

  sendJson(response, 404, { code: "not_found" });
});

server.listen(port, host);
process.on("SIGINT", () => server.close());
process.on("SIGTERM", () => server.close());

function setHeaders(response) {
  response.setHeader("Access-Control-Allow-Origin", frontendOrigin);
  response.setHeader("Access-Control-Allow-Credentials", "true");
  response.setHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
  response.setHeader("Access-Control-Allow-Headers", "Content-Type, X-CSRF-TOKEN, Idempotency-Key");
  response.setHeader("Cache-Control", "no-store");
  response.setHeader("X-Robots-Tag", "noindex, nofollow");
}

function sendJson(response, statusCode, body) {
  response.writeHead(statusCode, { "Content-Type": "application/json" });
  response.end(JSON.stringify(body));
}

function readSessionId(cookieHeader) {
  const session = cookieHeader?.match(/(?:^|;\s*)portfolio\.admin\.session=([^;]+)/)?.[1];
  return session?.startsWith("synthetic-admin-session-") ? session : null;
}

function getSessionState(sessionId) {
  let state = sessions.get(sessionId);
  if (!state) {
    const initialDocument = createDocument(
      initialDocumentId,
      initialRevisionId,
      "Synthetic owner handbook",
      "en",
      "# Synthetic owner content\n<script>synthetic</script>",
    );
    state = {
      documents: new Map([[initialDocument.documentId, initialDocument]]),
    };
    sessions.set(sessionId, state);
  }
  return state;
}

function createDocument(documentId, revisionId, title, locale, content) {
  const revision = {
    documentId,
    revisionId,
    revisionNumber: 1,
    title,
    locale,
    sourceReference: "owner-upload",
    contentHash,
    createdAt,
    approvedAt: createdAt,
    indexedAt: createdAt,
    isPublished: false,
    content,
  };
  return {
    documentId,
    locale,
    title,
    latestRevisionId: revisionId,
    publishedRevisionId: null,
    retracted: false,
    revisions: new Map([[revisionId, revision]]),
  };
}

function toSummary(document) {
  const latest = document.revisions.get(document.latestRevisionId);
  const active = document.publishedRevisionId
    ? document.revisions.get(document.publishedRevisionId)
    : null;
  return {
    documentId: document.documentId,
    title: document.title,
    locale: document.locale,
    activeRevisionId: active?.revisionId ?? null,
    activeRevisionNumber: active?.revisionNumber ?? null,
    latestRevisionId: latest.revisionId,
    latestRevisionNumber: latest.revisionNumber,
    latestRevisionState:
      latest.revisionId === active?.revisionId
        ? "published"
        : latest.indexedAt
          ? "indexed"
          : latest.approvedAt
            ? "approved"
            : "draft",
    publicationStatus: active ? "published" : document.retracted ? "retracted" : "not_published",
    createdAt: latest.createdAt,
    approvedAt: latest.approvedAt,
    indexedAt: latest.indexedAt,
  };
}

function toReview(document, revision) {
  return {
    documentId: document.documentId,
    revisionId: revision.revisionId,
    revisionNumber: revision.revisionNumber,
    title: revision.title,
    locale: revision.locale,
    sourceReference: revision.sourceReference,
    contentHash: revision.contentHash,
    createdAt: revision.createdAt,
    approvedAt: revision.approvedAt,
    indexedAt: revision.indexedAt,
    isPublished: document.publishedRevisionId === revision.revisionId,
    content: revision.content,
  };
}

function hasValidMutationHeaders(request) {
  return (
    request.headers.origin === frontendOrigin &&
    request.headers["x-csrf-token"] === requestToken &&
    typeof request.headers["idempotency-key"] === "string"
  );
}

async function readBody(request) {
  const chunks = [];
  for await (const chunk of request) {
    chunks.push(Buffer.from(chunk));
  }
  return Buffer.concat(chunks);
}
