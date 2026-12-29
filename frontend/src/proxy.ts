import { NextResponse, type NextRequest } from "next/server";

export function proxy(request: NextRequest) {
  if (/^\/(?:es|en)\/admin(?:\/|$)/.test(request.nextUrl.pathname)) {
    const response = NextResponse.next();
    response.headers.set("Cache-Control", "private, no-store");
    response.headers.set("X-Robots-Tag", "noindex, nofollow");
    return response;
  }

  return NextResponse.redirect(new URL("/es", request.url));
}

export const config = { matcher: ["/", "/es/admin/:path*", "/en/admin/:path*"] };
