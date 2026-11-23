import { useQuery } from "@tanstack/react-query";
import { ArrowLeft } from "lucide-react";
import { Link, useParams } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Card, EmptyState, ErrorBanner, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { EntrySummaryLine, formatDate, kindLabels, webRouteFor } from "./entries";

export function EntryPage() {
  const { token } = useWorkspace();
  const { entryId = "" } = useParams();

  const entry = useQuery({
    queryKey: ["timeline", token, "entry", entryId],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/timeline/{entryId}", { params: { path: { token, entryId } } })),
  });
  const chain = useQuery({
    queryKey: ["timeline", token, "chain", entryId],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/timeline/{entryId}/chain", { params: { path: { token, entryId } } })).items,
  });

  const route = entry.data ? webRouteFor(entry.data, token) : null;

  return (
    <div className="p-8">
      <Link to=".." relative="path" className="mb-3 inline-flex items-center gap-1 text-sm text-fg-muted hover:text-fg">
        <ArrowLeft className="size-4" aria-hidden /> Timeline
      </Link>
      <PageHeader title="Detalhe da entrada" />

      {entry.isPending && <Spinner />}
      {entry.isError && <ErrorBanner message={messageOf(entry.error)} />}
      {entry.data && (
        <Card className="mb-6">
          <EntrySummaryLine entry={entry.data} />
          <dl className="mt-3 grid gap-2 text-sm sm:grid-cols-3">
            <div>
              <dt className="text-xs text-fg-muted">Quando</dt>
              <dd>{formatDate(entry.data.occurredAt)}</dd>
            </div>
            <div>
              <dt className="text-xs text-fg-muted">Origem</dt>
              <dd className="font-mono text-xs">
                {entry.data.source.kind} · {entry.data.source.id}
              </dd>
            </div>
            {entry.data.summary.sizeBytes != null && (
              <div>
                <dt className="text-xs text-fg-muted">Tamanho</dt>
                <dd>{entry.data.summary.sizeBytes} B</dd>
              </div>
            )}
            {entry.data.summary.totals && (
              <div>
                <dt className="text-xs text-fg-muted">Totais</dt>
                <dd>{JSON.stringify(entry.data.summary.totals)}</dd>
              </div>
            )}
          </dl>
          {route && (
            <Link to={route} className="mt-4 inline-flex h-9 items-center rounded-md bg-accent px-3.5 text-sm font-medium text-accent-fg hover:opacity-90">
              Abrir no Event Inspector
            </Link>
          )}
        </Card>
      )}

      <h2 className="mb-3 text-base font-semibold">Cadeia</h2>
      {chain.isPending && <Spinner label="Carregando a cadeia" />}
      {chain.isError && <ErrorBanner message={messageOf(chain.error)} />}
      {chain.data?.length === 0 && <EmptyState title="Sem cadeia" description="Esta entrada não tem origem nem desdobramentos." />}
      {chain.data && chain.data.length > 0 && (
        <ol className="flex flex-col gap-2" aria-label="Cadeia">
          {chain.data.map((item, index) => (
            <li key={`${item.source.kind}-${item.source.id}-${index}`} className="flex items-start gap-3">
              <span className="mt-2 size-2 shrink-0 rounded-full bg-accent" aria-hidden />
              {item.entry ? (
                item.entry.id === entryId ? (
                  <div className="flex-1 rounded-md border border-accent px-3 py-2" aria-current="true">
                    <EntrySummaryLine entry={item.entry} />
                  </div>
                ) : (
                  <Link to={`../${item.entry.id}`} relative="path" className="flex-1 rounded-md border border-border px-3 py-2 hover:bg-surface-muted">
                    <EntrySummaryLine entry={item.entry} />
                  </Link>
                )
              ) : (
                <div className="flex-1 rounded-md border border-dashed border-border px-3 py-2 text-sm text-fg-muted">
                  {kindLabels[item.source.kind] ?? item.source.kind} sem entrada na timeline ({item.source.id})
                </div>
              )}
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}
