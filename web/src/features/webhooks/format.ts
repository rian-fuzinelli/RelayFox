export function formatDate(iso: string): string {
  return new Date(iso).toLocaleString("pt-BR");
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** Pretty-prints JSON bodies; returns anything else unchanged. */
export function prettyBody(body: string, format: string): string {
  if (format !== "json") return body;
  try {
    return JSON.stringify(JSON.parse(body), null, 2);
  } catch {
    return body;
  }
}

/** The public capture URL of an inbox, built from the page origin (the API sits behind the same host). */
export function captureUrl(inboxToken: string): string {
  return `${window.location.origin}/in/${inboxToken}`;
}
