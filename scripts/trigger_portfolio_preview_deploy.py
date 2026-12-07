"""Request a Render preview deploy pinned to the migrated Git commit."""
import os
import re
import sys
import urllib.error
import urllib.parse
import urllib.request


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def deployment_url(hook, commit):
    parsed = urllib.parse.urlsplit(hook)
    if (parsed.scheme != "https" or parsed.netloc != "api.render.com"
            or parsed.path != "/deploy/srv-dc8lcquq1p3s738fmhtg"
            or parsed.fragment or not re.fullmatch(r"[0-9a-f]{40}", commit)):
        raise ValueError("Invalid preview deploy configuration")
    params = urllib.parse.parse_qs(parsed.query, strict_parsing=True)
    if set(params) != {"key"} or len(params["key"]) != 1 or not params["key"][0]:
        raise ValueError("Invalid preview deploy hook")
    query = urllib.parse.urlencode({"key": params["key"][0], "ref": commit})
    return urllib.parse.urlunsplit(parsed._replace(query=query))


def main():
    try:
        url = deployment_url(os.environ.get("RENDER_PREVIEW_DEPLOY_HOOK", ""),
                             os.environ.get("GITHUB_SHA", ""))
        request = urllib.request.Request(url, data=b"", method="POST")
        with urllib.request.build_opener(NoRedirect()).open(request, timeout=30) as response:
            if not 200 <= response.status < 300:
                raise ValueError("Unexpected deployment response")
    except (ValueError, OSError):
        print("Render preview deployment request failed; inspect Render dashboard.", file=sys.stderr)
        return 1
    print("Render accepted preview deployment request; check dashboard for completion.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
