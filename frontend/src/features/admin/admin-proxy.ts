import { NextResponse } from "next/server";

const maximumRequestBytes = 320 * 1024;
const requestTimeoutMilliseconds = 10_000;
const allowedRequestHeaders = [
  "content-type",
  "cookie",
  "idempotency-key",
  "origin",
  "x-csrf-token",
];
const allowedResponseHeaders = ["cache-control", "content-type", "location", "x-robots-tag"];

export function isAllowedAdminProxyRequest(method: string, pathname: string): boolean {
  if (method === "GET" && pathname === "/signin-github") return true;
  if (
    method === "GET" &&
    ["/api/admin/auth/github", "/api/admin/auth/mfa/challenge", "/api/admin/auth/session"].includes(
      pathname,
    )
  ) {
    return true;
  }
  if (
    method === "POST" &&
    ["/api/admin/auth/mfa/verify", "/api/admin/auth/logout"].includes(pathname)
  ) {
    return true;
  }
  if (pathname === "/api/admin/knowledge/documents") {
    return method === "GET" || method === "POST";
  }

  const guid = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";
  const documentPath = `/api/admin/knowledge/documents/${guid}`;
  const revisionPath = `${documentPath}/revisions/${guid}`;
  if (method === "GET") return new RegExp(`^${revisionPath}$`, "i").test(pathname);
  if (method === "POST") {
    return new RegExp(
      `^(?:${revisionPath}/(?:publish|reindex)|${documentPath}/retract)$`,
      "i",
    ).test(pathname);
  }
  return false;
}

export async function proxyAdminRequest(request: Request, pathname: string): Promise<Response> {
  if (!isAllowedAdminProxyRequest(request.method, pathname)) {
    return problem(404, "not_found");
  }

  const configuration = readConfiguration();
  if (!configuration) return problem(503, "admin_unavailable");

  const declaredLength = Number(request.headers.get("content-length") ?? "0");
  if (!Number.isFinite(declaredLength) || declaredLength > maximumRequestBytes) {
    return problem(413, "request_too_large");
  }

  const body = await readBoundedBody(request);
  if (body === null) return problem(413, "request_too_large");

  const destination = new URL(pathname, configuration.backendOrigin);
  destination.search = new URL(request.url).search;
  const headers = new Headers();
  for (const name of allowedRequestHeaders) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }
  headers.set("x-portfolio-admin-proxy", configuration.proxySecret);
  headers.set("x-portfolio-external-origin", configuration.externalOrigin);

  try {
    const backendResponse = await fetch(destination, {
      method: request.method,
      headers,
      body,
      cache: "no-store",
      redirect: "manual",
      signal: AbortSignal.timeout(requestTimeoutMilliseconds),
    });
    const responseHeaders = new Headers();
    for (const name of allowedResponseHeaders) {
      const value = backendResponse.headers.get(name);
      if (value) responseHeaders.set(name, value);
    }
    for (const cookie of backendResponse.headers.getSetCookie()) {
      responseHeaders.append("set-cookie", cookie);
    }
    responseHeaders.set("cache-control", "no-store");
    responseHeaders.set("x-robots-tag", "noindex, nofollow");
    return new Response(backendResponse.body, {
      status: backendResponse.status,
      headers: responseHeaders,
    });
  } catch (error: unknown) {
    if (!(error instanceof TypeError || error instanceof DOMException)) throw error;
    return problem(503, "admin_unavailable");
  }
}

function readConfiguration(): {
  backendOrigin: string;
  externalOrigin: string;
  proxySecret: string;
} | null {
  const backendOrigin = parseOrigin(process.env.PORTFOLIO_ADMIN_BACKEND_URL);
  const externalOrigin = parseOrigin(process.env.PORTFOLIO_ADMIN_ORIGIN);
  const proxySecret = process.env.PORTFOLIO_ADMIN_PROXY_SECRET;
  return backendOrigin && externalOrigin && proxySecret && proxySecret.length >= 32
    ? { backendOrigin, externalOrigin, proxySecret }
    : null;
}

function parseOrigin(value: string | undefined): string | null {
  if (!value) return null;
  try {
    const url = new URL(value);
    if (!(["http:", "https:"] as string[]).includes(url.protocol) || url.username || url.password) {
      return null;
    }
    return url.origin === value ? value : null;
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return null;
  }
}

async function readBoundedBody(request: Request): Promise<ArrayBuffer | undefined | null> {
  if (request.method === "GET" || request.method === "HEAD" || !request.body) return undefined;
  const reader = request.body.getReader();
  const chunks: Uint8Array[] = [];
  let total = 0;
  while (true) {
    const chunk = await reader.read();
    if (chunk.done) break;
    total += chunk.value.byteLength;
    if (total > maximumRequestBytes) {
      await reader.cancel();
      return null;
    }
    chunks.push(chunk.value);
  }

  const body = new ArrayBuffer(total);
  const bodyBytes = new Uint8Array(body);
  let offset = 0;
  for (const chunk of chunks) {
    bodyBytes.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return body;
}

function problem(status: number, code: string): NextResponse {
  return NextResponse.json(
    { type: "about:blank", title: code, status, code },
    {
      status,
      headers: { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" },
    },
  );
}
