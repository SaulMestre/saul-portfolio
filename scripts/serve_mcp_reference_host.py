"""Serve the official reference host bundles locally without its dev dependencies.

Only the two fixed HTML files and the fixed server list are served. The sandbox
uses a separate origin and a CSP at least as restrictive as the upstream example
for the portfolio's resource (which requires no external network permissions).
This is a test fixture, never a production server.
"""

from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
from pathlib import Path
import sys
import threading
from urllib.parse import urlsplit


SANDBOX_CSP = "; ".join((
    "default-src 'none'",
    "script-src 'self' 'unsafe-inline' 'unsafe-eval' blob: data:",
    "style-src 'self' 'unsafe-inline' blob: data:",
    "img-src 'self' data: blob:",
    "font-src 'self' data: blob:",
    "media-src 'self' data: blob:",
    "connect-src 'none'",
    "worker-src 'none'",
    "frame-src 'self' about:",
    "object-src 'none'",
    "base-uri 'none'",
    "form-action 'none'",
))


def handler(routes, csp=None):
    class FixedRouteHandler(BaseHTTPRequestHandler):
        def do_GET(self):
            path = urlsplit(self.path).path
            if path not in routes:
                self.send_error(404)
                return
            body, content_type = routes[path]
            self.send_response(200)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            if csp:
                self.send_header("Content-Security-Policy", csp)
            self.end_headers()
            self.wfile.write(body)

    return FixedRouteHandler


def main():
    directory = Path(sys.argv[1]).resolve(strict=True)
    index = (directory / "dist-host/index.html").read_bytes()
    sandbox = (directory / "dist-sandbox/sandbox.html").read_bytes()
    if not index or not sandbox:
        raise ValueError("Reference host bundles must not be empty")
    html = "text/html; charset=utf-8"
    servers = json.dumps(["http://localhost:5080/mcp"]).encode()
    host = ThreadingHTTPServer(("127.0.0.1", 8080), handler({
        "/": (index, html),
        "/index.html": (index, html),
        "/api/servers": (servers, "application/json"),
    }))
    proxy = ThreadingHTTPServer(("127.0.0.1", 8081), handler({
        "/sandbox.html": (sandbox, html),
    }, SANDBOX_CSP))
    thread = threading.Thread(target=proxy.serve_forever, daemon=True)
    thread.start()
    try:
        host.serve_forever()
    finally:
        proxy.shutdown()
        proxy.server_close()
        host.server_close()


if __name__ == "__main__":
    main()
