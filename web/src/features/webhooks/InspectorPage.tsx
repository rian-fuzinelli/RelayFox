import { useInfiniteQuery, useQuery, useQueryClient, type InfiniteData } from "@tanstack/react-query";
import { ArrowLeft } from "lucide-react";
import { Link, useParams, useSearchParams } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import type { components } from "@/api/schema";
import { useHubSubscription, type HubStatus } from "@/realtime/hub";
import { Badge, Button, cn, EmptyState, ErrorBanner, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { CopyButton } from "./CopyButton";
import { EventDetail } from "./EventDetail";
import { formatBytes, formatDate } from "./format";

type EventSummary = components["schemas"]["EventSummaryResponse"];
type EventsPage = components["schemas"]["ListEventsResponse"];
/** What the inbox hub pushes on `EventCaptured` (the summary plus the inbox token). */
export type CapturedMessage = EventSummary & { inboxToken: string };

const statusLabel: Record<HubStatus, string> = {
  connecting: "Conectando…",
  connected: "Ao vivo",
  reconnecting: "Reconectando…",
  disconnected: "Desconectado",
};

export function InspectorPage() {
  const { token } = useWorkspace();
  const { inboxToken = "" } = useParams();
  const [search, setSearch] = useSearchParams();
  const selected = search.get("event");
  const queryClient = useQueryClient();
  const queryKey = ["webhooks", token, "events", inboxToken];

  // The public capture URL comes from the API (its PublicBaseUrl), not from this page's origin:
  // the web app may be served from a different host than the one webhooks must reach.
  const inbox = useQuery({
    queryKey: ["webhooks", token, "inbox", inboxToken],
    queryFn: async () => unwrap(await api.GET("/api/inboxes/{token}", { params: { path: { token: inboxToken } } })),
  });

  const events = useInfiniteQuery({
    queryKey,
    initialPageParam: null as string | null,
    queryFn: async ({ pageParam }) =>
      unwrap(
        await api.GET("/api/inboxes/{token}/events", {
          params: { path: { token: inboxToken }, query: pageParam ? { Cursor: pageParam, Limit: 50 } : { Limit: 50 } },
        }),
      ),
    getNextPageParam: (last) => last.nextCursor,
  });

  const status = useHubSubscription<CapturedMessage>({
    hub: "/hubs/inbox",
    eventName: "EventCaptured",
    subscribeArg: inboxToken,
    onMessage: (message) => {
      if (message.inboxToken !== inboxToken) return;
      const summary: EventSummary = {
        id: message.id,
        receivedAt: message.receivedAt,
        method: message.method,
        path: message.path,
        contentType: message.contentType,
        sizeBytes: message.sizeBytes,
        sourceIp: message.sourceIp,
      };
      queryClient.setQueryData<InfiniteData<EventsPage, string | null>>(queryKey, (data) => {
        if (!data) return data;
        if (data.pages.some((page) => page.items.some((item) => item.id === summary.id))) return data;
        const [first, ...rest] = data.pages;
        return { ...data, pages: [{ ...(first ?? { nextCursor: null }), items: [summary, ...(first?.items ?? [])] }, ...rest] };
      });
    },
  });

  const items = events.data?.pages.flatMap((page) => page.items) ?? [];
  const url = inbox.data?.url ?? "";

  return (
    <div className="p-8">
      <Link to="../.." relative="path" className="mb-3 inline-flex items-center gap-1 text-sm text-fg-muted hover:text-fg">
        <ArrowLeft className="size-4" aria-hidden /> Inboxes
      </Link>
      <PageHeader
        title="Event Inspector"
        description={url}
        actions={
          <>
            <Badge tone={status === "connected" ? "success" : status === "disconnected" ? "danger" : "warning"} aria-live="polite">
              {statusLabel[status]}
            </Badge>
            <CopyButton value={url} label="Copiar URL de captura" />
          </>
        }
      />

      <div className="grid gap-6 lg:grid-cols-[minmax(0,22rem)_minmax(0,1fr)]">
        <section aria-label="Eventos">
          {events.isPending && <Spinner />}
          {events.isError && <ErrorBanner message={messageOf(events.error)} />}
          {events.isSuccess && items.length === 0 && (
            <EmptyState title="Nenhum evento ainda" description={`Envie um request para ${url} e ele aparece aqui na hora.`} />
          )}
          {items.length > 0 && (
            <ul className="flex flex-col gap-1" aria-label="Lista de eventos">
              {items.map((item) => (
                <li key={item.id}>
                  <button
                    type="button"
                    onClick={() => setSearch({ event: item.id })}
                    aria-current={selected === item.id ? "true" : undefined}
                    className={cn(
                      "flex w-full flex-col gap-0.5 rounded-md border border-transparent px-3 py-2 text-left text-sm hover:bg-surface-muted",
                      selected === item.id && "border-border bg-surface-muted",
                    )}
                  >
                    <span className="flex items-center gap-2">
                      <Badge tone="accent">{item.method}</Badge>
                      <span className="truncate font-mono">{item.path || "/"}</span>
                    </span>
                    <span className="text-xs text-fg-muted">
                      {formatDate(item.receivedAt)} · {formatBytes(item.sizeBytes)}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {events.hasNextPage && (
            <Button variant="secondary" className="mt-3 w-full" busy={events.isFetchingNextPage} onClick={() => void events.fetchNextPage()}>
              Carregar mais
            </Button>
          )}
        </section>

        <section aria-label="Detalhe do evento">
          {selected ? (
            <EventDetail inboxToken={inboxToken} eventId={selected} />
          ) : (
            <EmptyState title="Selecione um evento" description="Escolha um evento à esquerda para ver headers, body e reenviá-lo." />
          )}
        </section>
      </div>
    </div>
  );
}
