import { useInfiniteQuery, useQueryClient, type InfiniteData } from "@tanstack/react-query";
import { useState } from "react";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { useHubSubscription, type HubStatus } from "@/realtime/hub";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, Label, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { EntryRow, kindLabels, type Entry } from "./entries";

type Page = { items: Entry[]; nextCursor: string | null };
type Filters = { kinds: string[]; result: "" | "success" | "failure"; from: string; to: string };

const statusLabel: Record<HubStatus, string> = {
  connecting: "Conectando…",
  connected: "Ao vivo",
  reconnecting: "Reconectando…",
  disconnected: "Desconectado",
};

/** Whether a live entry belongs in the list under the current filters. */
function matches(entry: Entry, filters: Filters): boolean {
  if (filters.kinds.length > 0 && !filters.kinds.includes(entry.kind)) return false;
  if (filters.result === "success" && entry.isFailure) return false;
  if (filters.result === "failure" && !entry.isFailure) return false;
  if (filters.to && new Date(entry.occurredAt) > new Date(filters.to)) return false;
  if (filters.from && new Date(entry.occurredAt) < new Date(filters.from)) return false;
  return true;
}

const toIso = (local: string) => (local ? new Date(local).toISOString() : undefined);

export function TimelineList() {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  const [filters, setFilters] = useState<Filters>({ kinds: [], result: "", from: "", to: "" });
  const queryKey = ["timeline", token, "list", filters];

  const entries = useInfiniteQuery({
    queryKey,
    initialPageParam: null as string | null,
    queryFn: async ({ pageParam }) => {
      const query: Record<string, string | number> = { Limit: 50 };
      if (filters.kinds.length > 0) query.Kinds = filters.kinds.join(",");
      if (filters.result) query.Result = filters.result;
      const from = toIso(filters.from);
      const to = toIso(filters.to);
      if (from) query.From = from;
      if (to) query.To = to;
      if (pageParam) query.Cursor = pageParam;
      return unwrap(await api.GET("/api/workspaces/{token}/timeline", { params: { path: { token }, query } }));
    },
    getNextPageParam: (last) => last.nextCursor,
  });

  const status = useHubSubscription<Entry>({
    hub: "/hubs/timeline",
    eventName: "EntryAdded",
    subscribeArg: token,
    onMessage: (entry) => {
      if (!matches(entry, filters)) return;
      queryClient.setQueryData<InfiniteData<Page, string | null>>(queryKey, (data) => {
        if (!data) return data;
        if (data.pages.some((page) => page.items.some((item) => item.id === entry.id))) return data;
        const [first, ...rest] = data.pages;
        return { ...data, pages: [{ nextCursor: first?.nextCursor ?? null, items: [entry, ...(first?.items ?? [])] }, ...rest] };
      });
    },
  });

  function toggleKind(kind: string, on: boolean) {
    setFilters((current) => ({ ...current, kinds: on ? [...current.kinds, kind] : current.kinds.filter((k) => k !== kind) }));
  }

  const items = entries.data?.pages.flatMap((page) => page.items) ?? [];
  const filtered = filters.kinds.length > 0 || filters.result !== "" || filters.from !== "" || filters.to !== "";

  return (
    <div className="p-8">
      <PageHeader
        title="Timeline"
        description="Tudo o que aconteceu no workspace: webhooks, execuções, mocks, replays e runs."
        actions={
          <Badge tone={status === "connected" ? "success" : status === "disconnected" ? "danger" : "warning"} aria-live="polite">
            {statusLabel[status]}
          </Badge>
        }
      />

      <Card className="mb-6">
        <form className="flex flex-wrap items-end gap-6" aria-label="Filtros" onSubmit={(e) => e.preventDefault()}>
          <fieldset className="flex flex-col gap-1.5">
            <legend className="mb-1.5 text-sm font-medium">Tipos</legend>
            <div className="flex flex-wrap gap-3">
              {Object.entries(kindLabels).map(([kind, label]) => (
                <span key={kind} className="flex items-center gap-1.5">
                  <input
                    id={`kind-${kind}`}
                    type="checkbox"
                    checked={filters.kinds.includes(kind)}
                    onChange={(e) => toggleKind(kind, e.target.checked)}
                  />
                  <Label htmlFor={`kind-${kind}`} className="font-normal">
                    {label}
                  </Label>
                </span>
              ))}
            </div>
          </fieldset>
          <Field id="filter-result" label="Resultado">
            <select
              id="filter-result"
              className="h-9 rounded-md border border-border bg-surface px-2 text-sm"
              value={filters.result}
              onChange={(e) => setFilters((c) => ({ ...c, result: e.target.value as Filters["result"] }))}
            >
              <option value="">Todos</option>
              <option value="success">Sucesso</option>
              <option value="failure">Falha</option>
            </select>
          </Field>
          <Field id="filter-from" label="De">
            <Input id="filter-from" type="datetime-local" value={filters.from} onChange={(e) => setFilters((c) => ({ ...c, from: e.target.value }))} />
          </Field>
          <Field id="filter-to" label="Até">
            <Input id="filter-to" type="datetime-local" value={filters.to} onChange={(e) => setFilters((c) => ({ ...c, to: e.target.value }))} />
          </Field>
          {filtered && (
            <Button variant="ghost" onClick={() => setFilters({ kinds: [], result: "", from: "", to: "" })}>
              Limpar filtros
            </Button>
          )}
        </form>
      </Card>

      {entries.isPending && <Spinner />}
      {entries.isError && <ErrorBanner message={messageOf(entries.error)} />}
      {entries.isSuccess && items.length === 0 && (
        <EmptyState
          title={filtered ? "Nada com esses filtros" : "Nada aconteceu ainda"}
          description={filtered ? "Mude ou limpe os filtros." : "Envie um webhook ou execute um request: as entradas aparecem aqui ao vivo."}
        />
      )}
      {items.length > 0 && (
        <ul className="flex flex-col divide-y divide-border rounded-lg border border-border bg-surface" aria-label="Entradas da timeline">
          {items.map((entry) => (
            <li key={entry.id}>
              <EntryRow entry={entry} />
            </li>
          ))}
        </ul>
      )}
      {entries.hasNextPage && (
        <Button variant="secondary" className="mt-3" busy={entries.isFetchingNextPage} onClick={() => void entries.fetchNextPage()}>
          Carregar mais
        </Button>
      )}
    </div>
  );
}
