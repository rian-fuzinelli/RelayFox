import type { Schemas } from "@/api/client";

export type Pair = { key: number; name: string; value: string };
export type RequestSpec = Schemas["RequestDefinition"];

/** Everything the editor holds. Strings for inputs; converted to the API shape by `toSpec`. */
export type Draft = {
  method: string;
  url: string;
  query: Pair[];
  headers: Pair[];
  body: string;
  bodyEncoding: "text" | "base64";
  contentType: string;
  followRedirects: boolean;
  timeoutMs: string;
};

export const methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"] as const;

let nextKey = 1;
export const pair = (name = "", value = ""): Pair => ({ key: nextKey++, name, value });

export function emptyDraft(): Draft {
  return { method: "GET", url: "", query: [], headers: [], body: "", bodyEncoding: "text", contentType: "", followRedirects: true, timeoutMs: "" };
}

function toMultiMap(pairs: Pair[]): Record<string, string[]> | null {
  const map: Record<string, string[]> = {};
  for (const { name, value } of pairs) {
    const key = name.trim();
    if (!key) continue;
    (map[key] ??= []).push(value);
  }
  return Object.keys(map).length ? map : null;
}

function fromMultiMap(map: Record<string, string[]> | null | undefined): Pair[] {
  return Object.entries(map ?? {}).flatMap(([name, values]) => values.map((value) => pair(name, value)));
}

export function toSpec(draft: Draft): RequestSpec {
  const timeout = draft.timeoutMs.trim();
  return {
    method: draft.method,
    url: draft.url.trim(),
    headers: toMultiMap(draft.headers),
    query: toMultiMap(draft.query),
    body: draft.body === "" ? null : draft.body,
    bodyEncoding: draft.body === "" ? null : draft.bodyEncoding,
    contentType: draft.contentType.trim() || null,
    followRedirects: draft.followRedirects,
    timeoutMs: timeout === "" ? null : Number(timeout),
  };
}

export function fromSaved(saved: Schemas["SavedRequestResponse"]): Draft {
  return {
    method: saved.method,
    url: saved.url,
    query: fromMultiMap(saved.query),
    headers: fromMultiMap(saved.headers),
    body: saved.body ?? "",
    bodyEncoding: saved.bodyEncoding === "base64" ? "base64" : "text",
    contentType: saved.contentType ?? "",
    followRedirects: saved.followRedirects,
    timeoutMs: saved.timeoutMs?.toString() ?? "",
  };
}

/** Pretty-prints JSON bodies that arrive compact; leaves anything else untouched. */
export function formatBody(format: Schemas["BodyFormat"], body: string | null): string {
  if (body === null) return "";
  if (format !== "json") return body;
  try {
    return JSON.stringify(JSON.parse(body), null, 2);
  } catch {
    return body;
  }
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

export function statusTone(status: number | null | undefined): "success" | "warning" | "danger" | "neutral" {
  if (!status) return "neutral";
  if (status < 300) return "success";
  if (status < 400) return "warning";
  return "danger";
}

const outcomeLabels: Record<string, string> = {
  success: "Sucesso",
  blocked_destination: "Destino bloqueado",
  timeout: "Tempo esgotado",
  dns: "Falha de DNS",
  connection_refused: "Conexão recusada",
  tls: "Falha de TLS",
  network: "Erro de rede",
  too_many_redirects: "Redirecionamentos demais",
};

export const outcomeLabel = (outcome: string) => outcomeLabels[outcome] ?? outcome;
