import { Pencil, Plus, RefreshCw, Trash2 } from "lucide-react";
import { useState, type FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, PageHeader, Spinner, cn } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { CopyButton } from "./CopyButton";
import { EnvironmentSelect } from "./MocksList";
import { RuleForm } from "./RuleForm";
import { formatDate, useCalls, useMock, useMocksMutation, useRules, type Rule, type RuleBody } from "./api";

const tabs = [
  { id: "rules", label: "Regras" },
  { id: "calls", label: "Chamadas" },
] as const;

export function MockDetail() {
  const { token } = useWorkspace();
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const mock = useMock(id);
  const [tab, setTab] = useState<(typeof tabs)[number]["id"]>("rules");
  const [editing, setEditing] = useState<{ name: string; environment: string } | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);

  const update = useMocksMutation(async (t, body: { name: string; environment: string | null }) =>
    unwrap(await api.PUT("/api/workspaces/{token}/mocks/{id}", { params: { path: { token: t, id } }, body })),
  );
  const remove = useMocksMutation(async (t, _: null) =>
    unwrap(await api.DELETE("/api/workspaces/{token}/mocks/{id}", { params: { path: { token: t, id } } })),
  );

  if (mock.isPending) return <div className="p-8"><Spinner /></div>;
  if (mock.isError) return <div className="p-8"><ErrorBanner message={messageOf(mock.error)} /></div>;

  function save(event: FormEvent) {
    event.preventDefault();
    if (editing) update.mutate({ name: editing.name.trim(), environment: editing.environment || null }, { onSuccess: () => setEditing(null) });
  }

  return (
    <div className="p-8">
      {editing ? (
        <Card className="mb-6">
          <form onSubmit={save} aria-label="Editar mock server" className="flex flex-wrap items-end gap-3">
            <div className="min-w-64 flex-1">
              <Field id="edit-mock-name" label="Nome">
                <Input id="edit-mock-name" value={editing.name} onChange={(e) => setEditing({ ...editing, name: e.target.value })} required autoFocus />
              </Field>
            </div>
            <EnvironmentSelect id="edit-mock-env" value={editing.environment} onChange={(environment) => setEditing({ ...editing, environment })} />
            <Button type="submit" busy={update.isPending}>Salvar</Button>
            <Button variant="ghost" onClick={() => { setEditing(null); update.reset(); }}>Cancelar</Button>
          </form>
          {update.isError && <div className="mt-3"><ErrorBanner message={messageOf(update.error)} /></div>}
        </Card>
      ) : (
        <PageHeader
          title={mock.data.name}
          description={mock.data.environment ? `Environment: ${mock.data.environment}` : "Sem environment"}
          actions={
            <>
              <Button variant="secondary" onClick={() => setEditing({ name: mock.data.name, environment: mock.data.environment ?? "" })}>Editar</Button>
              <Button variant="danger" onClick={() => setConfirmDelete(true)}>Excluir</Button>
            </>
          }
        />
      )}
      {confirmDelete && (
        <div role="alertdialog" aria-label="Excluir mock server" className="mb-6 flex flex-wrap items-center gap-3 rounded-md border border-danger/40 bg-danger/10 px-4 py-3 text-sm">
          <span>Excluir “{mock.data.name}” com todas as regras e chamadas?</span>
          <Button variant="danger" busy={remove.isPending} onClick={() => remove.mutate(null, { onSuccess: () => void navigate(`/w/${token}/mocks`) })}>
            Confirmar exclusão
          </Button>
          <Button variant="ghost" onClick={() => setConfirmDelete(false)}>Cancelar</Button>
          {remove.isError && <ErrorBanner message={messageOf(remove.error)} />}
        </div>
      )}
      <Card className="mb-6 flex flex-wrap items-center gap-2 p-3">
        <span className="text-sm text-fg-muted">URL pública</span>
        <code className="min-w-0 flex-1 truncate font-mono text-sm" data-testid="mock-url">{mock.data.url}</code>
        <CopyButton value={mock.data.url} label="Copiar URL pública" />
      </Card>

      <div role="tablist" aria-label="Seções do mock server" className="mb-4 flex gap-1 border-b border-border">
        {tabs.map((t) => (
          <button
            key={t.id}
            type="button"
            role="tab"
            id={`mock-tab-${t.id}`}
            aria-selected={tab === t.id}
            aria-controls="mock-panel"
            onClick={() => setTab(t.id)}
            className={cn("-mb-px border-b-2 px-3 py-2 text-sm", tab === t.id ? "border-accent font-medium" : "border-transparent text-fg-muted hover:text-fg")}
          >
            {t.label}
          </button>
        ))}
      </div>
      <div role="tabpanel" id="mock-panel" aria-labelledby={`mock-tab-${tab}`}>
        {tab === "rules" ? <Rules mockId={id} /> : <Calls mockId={id} />}
      </div>
    </div>
  );
}

function Rules({ mockId }: { mockId: string }) {
  const rules = useRules(mockId);
  const [editing, setEditing] = useState<Rule | "new" | null>(null);
  const create = useMocksMutation(async (token, body: RuleBody) =>
    unwrap(await api.POST("/api/workspaces/{token}/mocks/{id}/rules", { params: { path: { token, id: mockId } }, body })),
  );
  const update = useMocksMutation(async (token, v: { ruleId: string; body: RuleBody }) =>
    unwrap(await api.PUT("/api/workspaces/{token}/mocks/{id}/rules/{ruleId}", { params: { path: { token, id: mockId, ruleId: v.ruleId } }, body: v.body })),
  );
  const remove = useMocksMutation(async (token, ruleId: string) =>
    unwrap(await api.DELETE("/api/workspaces/{token}/mocks/{id}/rules/{ruleId}", { params: { path: { token, id: mockId, ruleId } } })),
  );

  function close() {
    setEditing(null);
    create.reset();
    update.reset();
  }

  return (
    <div className="flex flex-col gap-4">
      {editing === null && (
        <div><Button onClick={() => setEditing("new")}><Plus className="size-4" aria-hidden /> Nova regra</Button></div>
      )}
      {editing === "new" && (
        <RuleForm busy={create.isPending} error={create.error} onCancel={close} onSubmit={(body) => create.mutate(body, { onSuccess: close })} />
      )}
      {remove.isError && <ErrorBanner message={messageOf(remove.error)} />}
      {rules.isPending && <Spinner label="Carregando as regras" />}
      {rules.isError && <ErrorBanner message={messageOf(rules.error)} />}
      {rules.data?.length === 0 && editing !== "new" && <EmptyState title="Nenhuma regra" description="Sem regras, toda chamada responde 404 no_mock_matched." />}
      {rules.data && rules.data.length > 0 && (
        <ul className="flex flex-col gap-2" aria-label="Regras">
          {rules.data.map((rule) =>
            editing !== null && editing !== "new" && editing.id === rule.id ? (
              <li key={rule.id}>
                <RuleForm rule={rule} busy={update.isPending} error={update.error} onCancel={close} onSubmit={(body) => update.mutate({ ruleId: rule.id, body }, { onSuccess: close })} />
              </li>
            ) : (
              <li key={rule.id} className={cn("flex flex-wrap items-center gap-3 rounded-lg border border-border bg-surface px-4 py-2.5", !rule.enabled && "opacity-60")}>
                <Badge tone="accent" className="font-mono">{rule.method}</Badge>
                <span className="font-mono text-sm">{rule.path}</span>
                <span className="text-sm font-medium">{rule.name}</span>
                <span className="text-xs text-fg-muted">→ {rule.response.status}{rule.delayMs > 0 && ` · ${rule.delayMs} ms`} · prioridade {rule.priority}</span>
                {!rule.enabled && <Badge>desativada</Badge>}
                {(Object.keys(rule.conditions.headers ?? {}).length > 0 || Object.keys(rule.conditions.query ?? {}).length > 0) && <Badge tone="warning">com condições</Badge>}
                <div className="ml-auto flex gap-1">
                  <Button variant="ghost" aria-label={`Editar regra ${rule.name}`} onClick={() => setEditing(rule)}><Pencil className="size-4" aria-hidden /></Button>
                  <Button variant="ghost" aria-label={`Excluir regra ${rule.name}`} onClick={() => { if (window.confirm(`Excluir a regra “${rule.name}”?`)) remove.mutate(rule.id); }}>
                    <Trash2 className="size-4" aria-hidden />
                  </Button>
                </div>
              </li>
            ),
          )}
        </ul>
      )}
    </div>
  );
}

const outcomeTone = { matched: "success", unmatched: "warning", payloadTooLarge: "danger", cancelled: "neutral" } as const;
const outcomeLabel = { matched: "casou", unmatched: "sem regra", payloadTooLarge: "body grande demais", cancelled: "cancelada" } as const;

function Calls({ mockId }: { mockId: string }) {
  const { token } = useWorkspace();
  const calls = useCalls(mockId);
  const items = calls.data?.pages.flatMap((page) => page.items) ?? [];
  return (
    <section aria-label="Chamadas" className="flex flex-col gap-3">
      <div>
        <Button variant="secondary" busy={calls.isRefetching && !calls.isFetchingNextPage} onClick={() => void calls.refetch()}>
          <RefreshCw className="size-4" aria-hidden /> Atualizar
        </Button>
      </div>
      {calls.isPending && <Spinner label="Carregando as chamadas" />}
      {calls.isError && <ErrorBanner message={messageOf(calls.error)} />}
      {calls.isSuccess && items.length === 0 && <EmptyState title="Nenhuma chamada ainda" description="Chame a URL pública para ver as chamadas aqui." />}
      {items.length > 0 && (
        <table className="w-full rounded-lg border border-border bg-surface text-left text-sm">
          <thead className="text-xs text-fg-muted">
            <tr><th className="px-3 py-2">Recebida</th><th>Método</th><th>Caminho</th><th>Resultado</th><th>Status</th><th className="px-3 text-right">Duração</th></tr>
          </thead>
          <tbody className="divide-y divide-border">
            {items.map((call) => (
              <tr key={call.id} className="hover:bg-surface-muted">
                <td className="px-3 py-1.5 text-fg-muted">{formatDate(call.receivedAt)}</td>
                <td className="font-mono">{call.method}</td>
                <td className="font-mono">
                  <Link className="hover:underline" to={`/w/${token}/mocks/${mockId}/calls/${call.id}`}>{call.path}</Link>
                </td>
                <td><Badge tone={outcomeTone[call.outcome]}>{outcomeLabel[call.outcome]}</Badge>{call.ruleName && <span className="ml-2 text-xs text-fg-muted">{call.ruleName}</span>}</td>
                <td className="font-mono">{call.status}</td>
                <td className="px-3 text-right font-mono">{call.durationMs} ms</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {calls.hasNextPage && (
        <div><Button variant="secondary" busy={calls.isFetchingNextPage} onClick={() => void calls.fetchNextPage()}>Carregar mais</Button></div>
      )}
    </section>
  );
}
