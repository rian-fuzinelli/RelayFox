import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Eye, Play, Save, Trash2 } from "lucide-react";
import { useId, useState, type FormEvent } from "react";
import { api, type Schemas } from "@/api/client";
import { ApiError, fieldError, messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, Label, Spinner, cn } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { emptyDraft, fromSaved, methods, toSpec, type Draft } from "./model";
import { ExecutionView, PairsEditor, RequestDetailView } from "./views";

const selectClass = "h-9 rounded-md border border-border bg-surface px-2 text-sm text-fg aria-[invalid=true]:border-danger";
const hasFieldErrors = (error: unknown) => error instanceof ApiError && Object.keys(error.fieldErrors).length > 0;
const optionalEnv = (environment: string) => (environment ? { environment } : {});

/** Environment picker shared by the editor and the history detail. Empty value = only global variables. */
export function EnvironmentPicker({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const { token } = useWorkspace();
  const id = useId();
  const environments = useQuery({
    queryKey: ["requests", token, "environments"],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/environments", { params: { path: { token } } })).items,
  });
  return (
    <div className="flex items-center gap-2">
      <Label htmlFor={id}>Environment</Label>
      <select id={id} className={selectClass} value={value} onChange={(event) => onChange(event.target.value)} disabled={environments.isPending}>
        <option value="">Só globais</option>
        {environments.data?.map((environment) => (
          <option key={environment.id} value={environment.name}>{environment.name}</option>
        ))}
      </select>
      {environments.isError && <span className="text-xs text-danger">Não foi possível carregar os environments.</span>}
    </div>
  );
}

function SavedList({ selectedId, onOpen, onRun, running }: { selectedId: string | null; onOpen: (id: string) => void; onRun: (id: string) => void; running: string | null }) {
  const { token } = useWorkspace();
  const saved = useQuery({
    queryKey: ["requests", token, "saved"],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/requests", { params: { path: { token } } })).items,
  });

  if (saved.isPending) return <Spinner label="Carregando requisições salvas" />;
  if (saved.isError) return <ErrorBanner message={messageOf(saved.error)} />;
  if (saved.data.length === 0) return <EmptyState title="Nada salvo ainda" description="Monte uma requisição e clique em Salvar para reutilizá-la." />;

  return (
    <ul aria-label="Requisições salvas" className="flex flex-col gap-1">
      {saved.data.map((item) => (
        <li key={item.id} className={cn("flex items-center gap-1 rounded-md hover:bg-surface-muted", selectedId === item.id && "bg-surface-muted")}>
          <button type="button" className="min-w-0 flex-1 px-2 py-1.5 text-left text-sm" aria-current={selectedId === item.id || undefined} onClick={() => onOpen(item.id)}>
            <span className="block truncate font-medium">{item.name}</span>
            <span className="block truncate font-mono text-xs text-fg-muted">{item.method} {item.url}</span>
          </button>
          <Button variant="ghost" aria-label={`Executar ${item.name}`} busy={running === item.id} onClick={() => onRun(item.id)}>
            {running !== item.id && <Play className="size-4" aria-hidden />}
          </Button>
        </li>
      ))}
    </ul>
  );
}

export function Studio() {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<Draft>(emptyDraft);
  const [name, setName] = useState("");
  const [savedId, setSavedId] = useState<string | null>(null);
  const [environment, setEnvironment] = useState("");
  const [result, setResult] = useState<{ kind: "execution"; data: Schemas["ExecutionDetailResponse"] } | { kind: "preview"; data: Schemas["PreviewResponse"] } | null>(null);
  const set = (patch: Partial<Draft>) => setDraft((current) => ({ ...current, ...patch }));
  const afterExecution = (data: Schemas["ExecutionDetailResponse"]) => {
    setResult({ kind: "execution", data });
    void queryClient.invalidateQueries({ queryKey: ["requests", token, "history"] });
  };

  const send = useMutation({
    mutationFn: async () =>
      unwrap(await api.POST("/api/workspaces/{token}/executions", { params: { path: { token }, query: optionalEnv(environment) }, body: toSpec(draft) })),
    onSuccess: afterExecution,
  });
  const preview = useMutation({
    mutationFn: async () =>
      unwrap(await api.POST("/api/workspaces/{token}/previews", { params: { path: { token }, query: optionalEnv(environment) }, body: toSpec(draft) })),
    onSuccess: (data) => setResult({ kind: "preview", data }),
  });
  const save = useMutation({
    mutationFn: async () => {
      const body = { name: name.trim(), ...toSpec(draft) };
      return savedId
        ? unwrap(await api.PUT("/api/workspaces/{token}/requests/{id}", { params: { path: { token, id: savedId } }, body }))
        : unwrap(await api.POST("/api/workspaces/{token}/requests", { params: { path: { token } }, body }));
    },
    onSuccess: async (saved) => {
      setSavedId(saved.id);
      await queryClient.invalidateQueries({ queryKey: ["requests", token, "saved"] });
    },
  });
  const remove = useMutation({
    mutationFn: async (id: string) => unwrap(await api.DELETE("/api/workspaces/{token}/requests/{id}", { params: { path: { token, id } } })),
    onSuccess: async () => {
      setSavedId(null);
      setName("");
      await queryClient.invalidateQueries({ queryKey: ["requests", token, "saved"] });
    },
  });
  const open = useMutation({
    mutationFn: async (id: string) => unwrap(await api.GET("/api/workspaces/{token}/requests/{id}", { params: { path: { token, id } } })),
    onSuccess: (saved) => {
      setDraft(fromSaved(saved));
      setName(saved.name);
      setSavedId(saved.id);
      save.reset();
      send.reset();
    },
  });
  const run = useMutation({
    mutationFn: async (id: string) =>
      unwrap(await api.POST("/api/workspaces/{token}/requests/{id}/execute", { params: { path: { token, id }, query: optionalEnv(environment) } })),
    onSuccess: afterExecution,
  });

  // Field errors come from whichever call failed last (send/preview validate the spec, save also the name).
  const formError = send.error ?? preview.error ?? save.error;
  const err = (field: string) => fieldError(formError, field);
  const fieldProps = (id: string, field: string) => {
    const error = err(field);
    return { id, "aria-invalid": error ? true : undefined, "aria-describedby": error ? `${id}-error` : undefined };
  };
  const failure = [send.error, preview.error, run.error, open.error, remove.error].find((error) => error && !hasFieldErrors(error));

  const submit = (event: FormEvent) => {
    event.preventDefault();
    preview.reset();
    setResult(null);
    send.mutate();
  };

  return (
    <div className="grid gap-6 lg:grid-cols-[16rem_minmax(0,1fr)]">
      <Card className="h-fit p-3">
        <div className="mb-2 flex items-center justify-between">
          <h2 className="text-sm font-semibold">Salvas</h2>
          <Button
            variant="ghost"
            className="h-7 px-2 text-xs"
            onClick={() => {
              setDraft(emptyDraft());
              setName("");
              setSavedId(null);
              setResult(null);
            }}
          >
            Nova
          </Button>
        </div>
        <SavedList selectedId={savedId} onOpen={(id) => open.mutate(id)} onRun={(id) => run.mutate(id)} running={run.isPending ? (run.variables ?? null) : null} />
      </Card>

      <div className="flex min-w-0 flex-col gap-6">
        <Card>
          <form onSubmit={submit} aria-label="Editor de requisição" className="flex flex-col gap-4">
            <div className="flex flex-wrap items-start gap-2">
              <div className="flex flex-col gap-1.5">
                <Label htmlFor="req-method" className="sr-only">Método</Label>
                <select {...fieldProps("req-method", "method")} className={selectClass} value={draft.method} onChange={(event) => set({ method: event.target.value })}>
                  {methods.map((method) => <option key={method}>{method}</option>)}
                </select>
              </div>
              <div className="min-w-60 flex-1">
                <Label htmlFor="req-url" className="sr-only">URL</Label>
                <Input {...fieldProps("req-url", "url")} placeholder="https://example.com ou {{baseUrl}}/orders" value={draft.url} onChange={(event) => set({ url: event.target.value })} />
                {err("url") && <p id="req-url-error" className="mt-1 text-xs text-danger">{err("url")}</p>}
                {err("method") && <p id="req-method-error" className="mt-1 text-xs text-danger">{err("method")}</p>}
              </div>
              <Button type="submit" busy={send.isPending}>
                {!send.isPending && <Play className="size-4" aria-hidden />} Enviar
              </Button>
              <Button variant="secondary" busy={preview.isPending} onClick={() => { send.reset(); setResult(null); preview.mutate(); }}>
                {!preview.isPending && <Eye className="size-4" aria-hidden />} Preview
              </Button>
            </div>

            <EnvironmentPicker value={environment} onChange={setEnvironment} />

            <div className="grid gap-4 xl:grid-cols-2">
              <PairsEditor label="Query params" pairs={draft.query} onChange={(query) => set({ query })} />
              <PairsEditor label="Headers" pairs={draft.headers} onChange={(headers) => set({ headers })} />
            </div>

            <div className="flex flex-col gap-1.5">
              <div className="flex flex-wrap items-center gap-4">
                <Label htmlFor="req-body">Corpo</Label>
                <fieldset className="flex gap-3 text-sm">
                  <legend className="sr-only">Codificação do corpo</legend>
                  {(["text", "base64"] as const).map((encoding) => (
                    <label key={encoding} className="flex items-center gap-1">
                      <input type="radio" name="bodyEncoding" value={encoding} checked={draft.bodyEncoding === encoding} onChange={() => set({ bodyEncoding: encoding })} />
                      {encoding === "text" ? "Texto/JSON" : "Base64"}
                    </label>
                  ))}
                </fieldset>
              </div>
              <textarea
                {...fieldProps("req-body", "body")}
                rows={6}
                className="rounded-md border border-border bg-surface p-3 font-mono text-xs text-fg aria-[invalid=true]:border-danger"
                value={draft.body}
                onChange={(event) => set({ body: event.target.value })}
              />
              {err("body") && <p id="req-body-error" className="text-xs text-danger">{err("body")}</p>}
            </div>

            <div className="grid gap-4 sm:grid-cols-3">
              <Field id="req-content-type" label="Content-Type" error={err("contentType")}>
                <Input {...fieldProps("req-content-type", "contentType")} placeholder="application/json" value={draft.contentType} onChange={(event) => set({ contentType: event.target.value })} />
              </Field>
              <Field id="req-timeout" label="Timeout (ms)" error={err("timeoutMs")}>
                <Input {...fieldProps("req-timeout", "timeoutMs")} inputMode="numeric" placeholder="padrão" value={draft.timeoutMs} onChange={(event) => set({ timeoutMs: event.target.value.replace(/\D/g, "") })} />
              </Field>
              <label className="flex items-center gap-2 self-end pb-2 text-sm">
                <input type="checkbox" checked={draft.followRedirects} onChange={(event) => set({ followRedirects: event.target.checked })} />
                Seguir redirecionamentos
              </label>
            </div>
          </form>

          <form
            className="mt-6 flex flex-wrap items-end gap-2 border-t border-border pt-4"
            aria-label="Salvar requisição"
            onSubmit={(event) => {
              event.preventDefault();
              send.reset();
              preview.reset();
              save.mutate();
            }}
          >
            <div className="min-w-48 flex-1">
              <Field id="req-name" label="Nome" error={err("name")}>
                <Input {...fieldProps("req-name", "name")} required value={name} onChange={(event) => setName(event.target.value)} placeholder="Listar pedidos" />
              </Field>
            </div>
            <Button type="submit" variant="secondary" busy={save.isPending}>
              {!save.isPending && <Save className="size-4" aria-hidden />} {savedId ? "Atualizar" : "Salvar"}
            </Button>
            {savedId && (
              <Button
                variant="danger"
                busy={remove.isPending}
                onClick={() => {
                  if (window.confirm(`Excluir "${name}"?`)) remove.mutate(savedId);
                }}
              >
                {!remove.isPending && <Trash2 className="size-4" aria-hidden />} Excluir
              </Button>
            )}
            {save.isSuccess && <span role="status" className="pb-2 text-sm text-success">Salvo.</span>}
          </form>
          {save.isError && !hasFieldErrors(save.error) && (
            <div className="mt-3"><ErrorBanner message={messageOf(save.error)} /></div>
          )}
        </Card>

        {failure && <ErrorBanner message={messageOf(failure)} />}

        <Card aria-live="polite">
          {result === null && !send.isPending && <EmptyState title="Nenhuma resposta ainda" description="Envie a requisição para ver status, tempo, headers e corpo." />}
          {send.isPending && <Spinner label="Enviando" />}
          {!send.isPending && result?.kind === "execution" && <ExecutionView execution={result.data} />}
          {!send.isPending && result?.kind === "preview" && (
            <div className="flex flex-col gap-3">
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="font-semibold">Preview</h2>
                <Badge tone="accent">{result.data.environmentName ?? "só globais"}</Badge>
              </div>
              <RequestDetailView request={result.data.request} title="Requisição resolvida" />
              <p className="text-sm">Variáveis usadas: {result.data.usedVariables.length ? result.data.usedVariables.join(", ") : "nenhuma"}</p>
              {result.data.missingVariables.length > 0 && <ErrorBanner message={`Variáveis não definidas: ${result.data.missingVariables.join(", ")}`} />}
            </div>
          )}
        </Card>
      </div>
    </div>
  );
}
