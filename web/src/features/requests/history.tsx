import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { RotateCcw } from "lucide-react";
import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, type Schemas } from "@/api/client";
import { ApiError, messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { formatBytes, outcomeLabel, statusTone } from "./model";
import { EnvironmentPicker } from "./studio";
import { ExecutionView, RequestDetailView } from "./views";

export const PAGE_SIZE = 20;

export function History() {
  const { token } = useWorkspace();
  const history = useInfiniteQuery({
    queryKey: ["requests", token, "history"],
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ pageParam }) =>
      unwrap(await api.GET("/api/workspaces/{token}/executions", { params: { path: { token }, query: { Limit: PAGE_SIZE, ...(pageParam ? { Cursor: pageParam } : {}) } } })),
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  });

  if (history.isPending) return <Spinner label="Carregando histórico" />;
  if (!history.data) return <ErrorBanner message={messageOf(history.error)} />;
  const items = history.data.pages.flatMap((page) => page.items);
  if (items.length === 0) return <EmptyState title="Nenhuma execução ainda" description="Cada requisição enviada aparece aqui." />;

  return (
    <Card className="p-0">
      <table className="w-full text-sm">
        <caption className="sr-only">Histórico de execuções</caption>
        <thead>
          <tr className="border-b border-border text-left text-fg-muted">
            <th className="px-4 py-2 font-medium">Quando</th>
            <th className="px-4 py-2 font-medium">Requisição</th>
            <th className="px-4 py-2 font-medium">Resultado</th>
            <th className="px-4 py-2 text-right font-medium">Tempo</th>
          </tr>
        </thead>
        <tbody>
          {items.map((item) => (
            <tr key={item.id} className="border-b border-border last:border-0 hover:bg-surface-muted">
              <td className="px-4 py-2 whitespace-nowrap text-fg-muted">{new Date(item.startedAt).toLocaleString("pt-BR")}</td>
              <td className="max-w-md px-4 py-2">
                <Link to={item.id} className="block truncate font-mono text-xs hover:underline">
                  <strong>{item.method}</strong> {item.url}
                </Link>
              </td>
              <td className="px-4 py-2">
                {item.statusCode ? <Badge tone={statusTone(item.statusCode)}>{item.statusCode}</Badge> : <Badge tone="danger">{outcomeLabel(item.outcome)}</Badge>}
              </td>
              <td className="px-4 py-2 text-right whitespace-nowrap text-fg-muted">
                {item.durationMs} ms{item.sizeBytes ? ` · ${formatBytes(item.sizeBytes)}` : ""}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {history.hasNextPage && (
        <div className="border-t border-border p-3 text-center">
          <Button variant="secondary" busy={history.isFetchingNextPage} onClick={() => void history.fetchNextPage()}>
            Carregar mais
          </Button>
        </div>
      )}
      {history.isFetchNextPageError && <div className="p-3"><ErrorBanner message={messageOf(history.error)} /></div>}
    </Card>
  );
}

type MaskedProblem = { code?: string; headers?: string[] };

function ReplayPanel({ execution }: { execution: Schemas["ExecutionDetailResponse"] }) {
  const { token } = useWorkspace();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [environment, setEnvironment] = useState(execution.environmentName ?? "");
  const [masked, setMasked] = useState<string[]>([]);
  const [values, setValues] = useState<Record<string, string>>({});

  const replay = useMutation({
    mutationFn: async () => {
      const set = Object.fromEntries(masked.map((name) => [name, [values[name] ?? ""]]));
      const result = await api.POST("/api/workspaces/{token}/replays/executions", {
        params: { path: { token } },
        body: {
          executionId: execution.id,
          environment: environment || null,
          overrides: masked.length
            ? { headers: { set, remove: null }, method: null, url: null, query: null, body: null, bodyEncoding: null, contentType: null }
            : null,
        },
      });
      // A masked header can't be replayed blindly: the API lists which ones it needs.
      const problem = result.error as MaskedProblem | undefined;
      if (problem?.code === "replay.masked_value" && problem.headers) {
        setMasked(problem.headers);
      }
      return unwrap(result);
    },
    onSuccess: async (created) => {
      await queryClient.invalidateQueries({ queryKey: ["requests", token, "history"] });
      void navigate(`../${created.executionId}`, { relative: "path" });
    },
  });
  const maskedError = replay.error instanceof ApiError && replay.error.code === "replay.masked_value";

  return (
    <form
      aria-label="Repetir execução"
      className="flex flex-col gap-3"
      onSubmit={(event) => {
        event.preventDefault();
        replay.mutate();
      }}
    >
      <div className="flex flex-wrap items-center gap-3">
        <EnvironmentPicker value={environment} onChange={setEnvironment} />
        <Button type="submit" busy={replay.isPending}>
          {!replay.isPending && <RotateCcw className="size-4" aria-hidden />} Repetir
        </Button>
      </div>
      {masked.length > 0 && (
        <div className="flex flex-col gap-2 rounded-md border border-warning/40 bg-warning/10 p-3">
          <p className="text-sm">Estes headers foram mascarados no histórico. Informe o valor para repetir:</p>
          {masked.map((name) => (
            <Field key={name} id={`masked-${name}`} label={name}>
              <Input id={`masked-${name}`} type="password" autoComplete="off" required value={values[name] ?? ""} onChange={(event) => setValues({ ...values, [name]: event.target.value })} />
            </Field>
          ))}
        </div>
      )}
      {replay.isError && !maskedError && <ErrorBanner message={messageOf(replay.error)} />}
    </form>
  );
}

export function ExecutionPage() {
  const { token } = useWorkspace();
  const { id = "" } = useParams();
  const execution = useQuery({
    queryKey: ["requests", token, "execution", id],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/executions/{executionId}", { params: { path: { token, executionId: id } } })),
  });

  return (
    <div className="flex flex-col gap-6">
      <Link to=".." relative="path" className="text-sm text-fg-muted hover:underline">← Voltar ao histórico</Link>
      {execution.isPending && <Spinner label="Carregando execução" />}
      {execution.isError && <ErrorBanner message={messageOf(execution.error)} />}
      {execution.data && (
        <>
          <Card>
            <ReplayPanel key={execution.data.id} execution={execution.data} />
          </Card>
          <Card>
            <h2 className="mb-3 font-semibold">Requisição enviada</h2>
            <RequestDetailView request={execution.data.request} title="Requisição enviada" />
          </Card>
          <Card>
            <h2 className="mb-3 font-semibold">Resposta</h2>
            <ExecutionView execution={execution.data} />
          </Card>
        </>
      )}
    </div>
  );
}
