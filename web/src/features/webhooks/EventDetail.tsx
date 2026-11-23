import { useMutation, useQuery } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import { fieldError, messageOf, unwrap } from "@/api/errors";
import type { components } from "@/api/schema";
import { Badge, Button, Card, ErrorBanner, Field, Input, Label, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { formatBytes, formatDate, prettyBody } from "./format";

type EventDetailResponse = components["schemas"]["EventDetailResponse"];

export function EventDetail({ inboxToken, eventId }: { inboxToken: string; eventId: string }) {
  const { token } = useWorkspace();
  const detail = useQuery({
    queryKey: ["webhooks", token, "event", inboxToken, eventId],
    queryFn: async () => unwrap(await api.GET("/api/inboxes/{token}/events/{eventId}", { params: { path: { token: inboxToken, eventId } } })),
  });

  if (detail.isPending) return <Spinner />;
  if (detail.isError) return <ErrorBanner message={messageOf(detail.error)} />;
  const event = detail.data;

  return (
    <div className="flex flex-col gap-4">
      <Card>
        <h2 className="flex flex-wrap items-center gap-2 text-base font-semibold">
          <Badge tone="accent">{event.method}</Badge>
          <span className="font-mono">
            {event.path || "/"}
            {event.queryString}
          </span>
        </h2>
        <dl className="mt-3 grid grid-cols-2 gap-x-6 gap-y-2 text-sm sm:grid-cols-4">
          <Info term="Recebido em" value={formatDate(event.receivedAt)} />
          <Info term="Tamanho" value={formatBytes(event.sizeBytes)} />
          <Info term="IP de origem" value={event.sourceIp ?? "—"} />
          <Info term="Content-Type" value={event.contentType ?? "—"} />
        </dl>
      </Card>

      {Object.keys(event.query).length > 0 && <KeyValues title="Query" values={event.query} />}
      <KeyValues title="Headers" values={event.headers} />

      <Card>
        <h3 className="mb-2 text-sm font-semibold">Body</h3>
        {event.bodyFormat === "binary" || event.body === null ? (
          <p className="text-sm text-fg-muted">Body binário ({formatBytes(event.sizeBytes)}), não exibido.</p>
        ) : event.body === "" ? (
          <p className="text-sm text-fg-muted">Sem body.</p>
        ) : (
          <pre className="max-h-96 overflow-auto rounded-md bg-surface-muted p-3 font-mono text-xs" data-testid="event-body">
            {prettyBody(event.body, event.bodyFormat)}
          </pre>
        )}
      </Card>

      <ReplayForm event={event} inboxToken={inboxToken} />
    </div>
  );
}

function Info({ term, value }: { term: string; value: string }) {
  return (
    <div>
      <dt className="text-xs text-fg-muted">{term}</dt>
      <dd className="truncate">{value}</dd>
    </div>
  );
}

function KeyValues({ title, values }: { title: string; values: Record<string, string[]> }) {
  const entries = Object.entries(values);
  return (
    <Card>
      <h3 className="mb-2 text-sm font-semibold">{title}</h3>
      {entries.length === 0 ? (
        <p className="text-sm text-fg-muted">Nenhum.</p>
      ) : (
        <table className="w-full text-left text-xs">
          <tbody>
            {entries.map(([key, list]) => (
              <tr key={key} className="border-t border-border first:border-t-0">
                <th scope="row" className="py-1 pr-4 align-top font-mono font-medium">
                  {key}
                </th>
                <td className="break-all py-1 font-mono">{list.join(", ")}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </Card>
  );
}

/** Parses "Name: value" lines into the replay's header edits. */
function parseHeaders(text: string): Record<string, string[]> | null {
  const result: Record<string, string[]> = {};
  for (const line of text.split("\n")) {
    const index = line.indexOf(":");
    if (index <= 0) continue;
    const name = line.slice(0, index).trim();
    const value = line.slice(index + 1).trim();
    (result[name] ??= []).push(value);
  }
  return Object.keys(result).length > 0 ? result : null;
}

function ReplayForm({ event, inboxToken }: { event: EventDetailResponse; inboxToken: string }) {
  const { token } = useWorkspace();
  const [targetUrl, setTargetUrl] = useState("");
  const [preservePath, setPreservePath] = useState(true);
  const [headers, setHeaders] = useState("");
  const [editBody, setEditBody] = useState(false);
  const [body, setBody] = useState(event.body ?? "");

  const replay = useMutation({
    mutationFn: async () => {
      const set = parseHeaders(headers);
      return unwrap(
        await api.POST("/api/workspaces/{token}/replays/events", {
          params: { path: { token } },
          body: {
            inboxToken,
            eventId: event.id,
            targetUrl,
            preservePath,
            environment: null,
            overrides:
              set || editBody
                ? {
                    method: null,
                    url: null,
                    headers: set ? { set, remove: null } : null,
                    query: null,
                    body: editBody ? body : null,
                    bodyEncoding: null,
                    contentType: null,
                  }
                : null,
          },
        }),
      );
    },
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    replay.mutate();
  }

  const urlError = fieldError(replay.error, "targetUrl");
  const result = replay.data;

  return (
    <Card>
      <h3 className="mb-3 text-sm font-semibold">Reenviar (replay)</h3>
      <form onSubmit={submit} className="flex flex-col gap-3" aria-label="Reenviar evento">
        <Field id="replay-url" label="URL de destino" error={urlError}>
          <Input
            id="replay-url"
            type="url"
            required
            placeholder="https://meu-servidor/webhooks"
            value={targetUrl}
            onChange={(e) => setTargetUrl(e.target.value)}
            aria-invalid={urlError ? true : undefined}
            aria-describedby={urlError ? "replay-url-error" : undefined}
          />
        </Field>
        <div className="flex items-center gap-2">
          <input id="replay-preserve" type="checkbox" checked={preservePath} onChange={(e) => setPreservePath(e.target.checked)} />
          <Label htmlFor="replay-preserve">Manter o path e a query originais</Label>
        </div>
        <Field id="replay-headers" label="Headers a definir (um por linha, Nome: valor)">
          <textarea
            id="replay-headers"
            rows={3}
            className="rounded-md border border-border bg-surface p-2 font-mono text-xs"
            placeholder="X-Debug: 1"
            value={headers}
            onChange={(e) => setHeaders(e.target.value)}
          />
        </Field>
        <div className="flex items-center gap-2">
          <input id="replay-edit-body" type="checkbox" checked={editBody} onChange={(e) => setEditBody(e.target.checked)} />
          <Label htmlFor="replay-edit-body">Editar o body</Label>
        </div>
        {editBody && (
          <Field id="replay-body" label="Body">
            <textarea
              id="replay-body"
              rows={6}
              className="rounded-md border border-border bg-surface p-2 font-mono text-xs"
              value={body}
              onChange={(e) => setBody(e.target.value)}
            />
          </Field>
        )}
        <div>
          <Button type="submit" busy={replay.isPending}>
            Reenviar
          </Button>
        </div>
      </form>
      {replay.isError && !urlError && (
        <div className="mt-3">
          <ErrorBanner message={messageOf(replay.error)} />
        </div>
      )}
      {result && (
        <div role="status" className="mt-3 rounded-md border border-border bg-surface-muted p-3 text-sm">
          <p className="flex flex-wrap items-center gap-2">
            <Badge tone={result.outcome === "success" ? "success" : "danger"}>{result.outcome}</Badge>
            <span className="font-mono">
              {result.method} {result.url}
            </span>
          </p>
          <p className="mt-1 text-fg-muted">
            Status {result.statusCode ?? "—"} · {result.durationMs} ms ·{" "}
            <Link to={`/w/${token}/timeline`} className="text-accent underline">
              ver na Timeline
            </Link>
          </p>
          <p className="mt-1 text-xs text-fg-muted">
            Execução <code className="font-mono">{result.executionId}</code>
          </p>
        </div>
      )}
    </Card>
  );
}
