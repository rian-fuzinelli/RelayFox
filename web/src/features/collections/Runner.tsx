import { Play } from "lucide-react";
import { useState, type FormEvent } from "react";
import { Link, useParams } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { flattenFolders, formatDate, useCollectionsMutation, useEnvironments, useRun, useRuns, useTree, type Run, type RunSummary } from "./api";

const select = "h-9 rounded-md border border-border bg-surface px-2 text-sm";

export function Runner({ collectionId }: { collectionId: string }) {
  const tree = useTree(collectionId);
  const environments = useEnvironments();
  const [folderId, setFolderId] = useState("");
  const [environment, setEnvironment] = useState("");
  const [stopOnFailure, setStopOnFailure] = useState(false);
  const run = useCollectionsMutation(async (token, body: { folderId: string | null; environment: string | null; stopOnFailure: boolean }) =>
    unwrap(await api.POST("/api/workspaces/{token}/collections/{id}/runs", { params: { path: { token, id: collectionId } }, body })),
  );

  function submit(event: FormEvent) {
    event.preventDefault();
    run.mutate({ folderId: folderId || null, environment: environment || null, stopOnFailure });
  }

  const folders = tree.data ? flattenFolders(tree.data.children) : [];

  return (
    <div className="flex flex-col gap-6">
      <Card>
        <form onSubmit={submit} aria-label="Rodar collection" className="flex flex-wrap items-end gap-4">
          <Field id="run-folder" label="Escopo">
            <select id="run-folder" className={select} value={folderId} onChange={(e) => setFolderId(e.target.value)}>
              <option value="">Collection inteira</option>
              {folders.map((f) => (
                <option key={f.id} value={f.id}>{"  ".repeat(f.depth)}Pasta: {f.name}</option>
              ))}
            </select>
          </Field>
          <Field id="run-env" label="Environment">
            <select id="run-env" className={select} value={environment} onChange={(e) => setEnvironment(e.target.value)}>
              <option value="">Nenhum</option>
              {environments.data?.map((env) => (
                <option key={env.id} value={env.name}>{env.name}</option>
              ))}
            </select>
          </Field>
          <label className="flex h-9 items-center gap-2 text-sm">
            <input type="checkbox" checked={stopOnFailure} onChange={(e) => setStopOnFailure(e.target.checked)} />
            Parar na primeira falha
          </label>
          <Button type="submit" busy={run.isPending}>
            <Play className="size-4" aria-hidden /> Rodar
          </Button>
        </form>
        {environments.isError && <p className="mt-2 text-xs text-fg-muted">Não foi possível listar os environments: {messageOf(environments.error)}</p>}
        {run.isError && <div className="mt-3"><ErrorBanner message={messageOf(run.error)} /></div>}
      </Card>
      {run.data && <RunResult run={run.data} />}
      <RunHistory collectionId={collectionId} />
    </div>
  );
}

const resultTone = { success: "success", failed: "danger", skipped: "neutral" } as const;
const resultLabel = { success: "sucesso", failed: "falhou", skipped: "pulado" } as const;
const statusLabel = { running: "rodando", completed: "concluída", stopped: "interrompida" } as const;

function Totals({ run }: { run: RunSummary }) {
  return (
    <dl className="flex flex-wrap gap-4 text-sm" aria-label="Totais">
      <div><dt className="inline text-fg-muted">Total </dt><dd className="inline font-semibold">{run.total}</dd></div>
      <div><dt className="inline text-fg-muted">Sucesso </dt><dd className="inline font-semibold text-success">{run.succeeded}</dd></div>
      <div><dt className="inline text-fg-muted">Falhas </dt><dd className="inline font-semibold text-danger">{run.failed}</dd></div>
      <div><dt className="inline text-fg-muted">Pulados </dt><dd className="inline font-semibold">{run.skipped}</dd></div>
    </dl>
  );
}

export function RunResult({ run }: { run: Run }) {
  return (
    <Card aria-label="Resultado da execução">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-semibold">Execução {statusLabel[run.status]}</h2>
        <Totals run={run} />
      </div>
      {run.items.length === 0 ? (
        <p className="text-sm text-fg-muted">Nenhum request neste escopo.</p>
      ) : (
        <table className="w-full text-left text-sm [&_td]:px-2 [&_td]:align-top [&_th]:px-2">
          <thead className="text-xs text-fg-muted">
            <tr><th className="py-1">#</th><th>Request</th><th>Resultado</th><th>Status</th><th className="text-right">Duração</th></tr>
          </thead>
          <tbody className="divide-y divide-border">
            {[...run.items].sort((a, b) => a.order - b.order).map((item) => (
              <tr key={item.order}>
                <td className="py-1.5 text-fg-muted">{item.order + 1}</td>
                <td>
                  <span className="font-medium">{item.name}</span>
                  {item.method && <span className="ml-2 break-all font-mono text-xs text-fg-muted">{item.method} {item.url}</span>}
                  {item.error && <p className="text-xs text-danger">{item.error}</p>}
                </td>
                <td><Badge tone={resultTone[item.result]}>{resultLabel[item.result]}</Badge></td>
                <td className="font-mono">{item.statusCode ?? "—"}</td>
                <td className="text-right font-mono">{item.durationMs} ms</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </Card>
  );
}

function RunHistory({ collectionId }: { collectionId: string }) {
  const { token } = useWorkspace();
  const runs = useRuns(collectionId);
  const items = runs.data?.pages.flatMap((page) => page.items) ?? [];
  return (
    <section aria-labelledby="run-history">
      <h2 id="run-history" className="mb-2 font-semibold">Histórico</h2>
      {runs.isPending && <Spinner />}
      {runs.isError && <ErrorBanner message={messageOf(runs.error)} />}
      {runs.isSuccess && items.length === 0 && <EmptyState title="Nenhuma execução ainda" />}
      {items.length > 0 && (
        <ul className="divide-y divide-border rounded-lg border border-border bg-surface">
          {items.map((run) => (
            <li key={run.id}>
              <Link to={`/w/${token}/collections/${collectionId}/runs/${run.id}`} className="flex flex-wrap items-center justify-between gap-3 px-4 py-2.5 hover:bg-surface-muted">
                <span className="text-sm">{formatDate(run.startedAt)} <Badge>{statusLabel[run.status]}</Badge>{run.environment && <Badge className="ml-1" tone="accent">{run.environment}</Badge>}</span>
                <Totals run={run} />
              </Link>
            </li>
          ))}
        </ul>
      )}
      {runs.hasNextPage && (
        <Button variant="secondary" className="mt-3" busy={runs.isFetchingNextPage} onClick={() => void runs.fetchNextPage()}>Carregar mais</Button>
      )}
    </section>
  );
}

export function RunDetailPage() {
  const { token } = useWorkspace();
  const { id = "", runId = "" } = useParams();
  const run = useRun(runId);
  return (
    <div className="p-8">
      <PageHeader
        title="Detalhe da execução"
        description={run.data ? `Iniciada em ${formatDate(run.data.startedAt)} · concluída em ${formatDate(run.data.completedAt)}` : undefined}
        actions={<Link className="text-sm text-accent hover:underline" to={`/w/${token}/collections/${id}`}>← Voltar à collection</Link>}
      />
      {run.isPending && <Spinner />}
      {run.isError && <ErrorBanner message={messageOf(run.error)} />}
      {run.data && (
        <>
          <p className="mb-4 text-sm text-fg-muted">
            Environment: {run.data.environment ?? "nenhum"} · Parar na falha: {run.data.stopOnFailure ? "sim" : "não"} · Escopo: {run.data.folderId ? "pasta" : "collection inteira"}
          </p>
          <RunResult run={run.data} />
        </>
      )}
    </div>
  );
}
