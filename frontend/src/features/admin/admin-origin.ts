export function getAdminBrowserOrigin(
  configuredAdminOrigin: string | undefined,
  fallbackApiUrl: string | undefined,
): string | null {
  return parseOrigin(configuredAdminOrigin) ?? parseOrigin(fallbackApiUrl);
}

function parseOrigin(value: string | undefined): string | null {
  if (!value) return null;
  try {
    const url = new URL(value);
    if ((url.protocol !== "http:" && url.protocol !== "https:") || url.username || url.password) {
      return null;
    }
    return url.origin;
  } catch (error: unknown) {
    if (!(error instanceof TypeError)) throw error;
    return null;
  }
}
