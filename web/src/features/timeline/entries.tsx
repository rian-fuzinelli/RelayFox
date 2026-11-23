import { Link } from "react-router";
import type { components } from "@/api/schema";
import { Badge } from "@/ui";

export type Entry = components["schemas"]["TimelineEntryDto"];

export const kindLabels: Record<string, string> = {
  webhook: "Webhook",
  execution: "Execução",
  mock_call: "Chamada de mock",
  replay: "Replay",
  run: "Run de coleção",
};

export function formatDate(iso: string): string {
  return new Date(iso).toLocaleString("pt-BR");
}

/**
 * Maps an entry's API `detailUrl` to a web route, when the web has a screen for it.
 * Today only webhook events have one (the Event Inspector); other kinds show their summary.
 */
export function webRouteFor(entry: Entry, workspaceToken: string): string | null {
  const match = entry.detailUrl?.match(/^\/api\/inboxes\/([^/]+)\/events\/([^/]+)$/);
  if (!match) return null;
  return `/w/${workspaceToken}/webhooks/inboxes/${match[1]}?event=${match[2]}`;
}

export function EntrySummaryLine({ entry }: { entry: Entry }) {
  const { method, target, statusCode, outcome, durationMs } = entry.summary;
  return (
    <span className="flex min-w-0 flex-wrap items-center gap-2 text-sm">
      <Badge tone="accent">{kindLabels[entry.kind] ?? entry.kind}</Badge>
      {entry.isFailure ? <Badge tone="danger">Falha</Badge> : <Badge tone="success">Sucesso</Badge>}
      {method && <span className="font-mono font-medium">{method}</span>}
      {target && <span className="truncate font-mono">{target}</span>}
      <span className="text-fg-muted">
        {[statusCode != null ? `status ${statusCode}` : null, outcome, durationMs != null ? `${durationMs} ms` : null].filter(Boolean).join(" · ")}
      </span>
    </span>
  );
}

export function EntryRow({ entry }: { entry: Entry }) {
  return (
    <Link to={entry.id} className="flex flex-col gap-1 rounded-md px-3 py-2 hover:bg-surface-muted" aria-label={`${kindLabels[entry.kind] ?? entry.kind} em ${formatDate(entry.occurredAt)}`}>
      <EntrySummaryLine entry={entry} />
      <span className="text-xs text-fg-muted">{formatDate(entry.occurredAt)}</span>
    </Link>
  );
}
