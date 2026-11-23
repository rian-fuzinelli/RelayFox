import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Layers } from "lucide-react";
import { useState, type FormEvent, type ReactNode } from "react";
import { api } from "@/api/client";
import { ApiError, fieldError, messageOf, unwrap } from "@/api/errors";
import type { FeatureDefinition } from "@/features/registry";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, PageHeader, Spinner, cn } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { duplicateNames, toDtos, toRows, VariablesEditor, type VariableRow } from "./variables";

function GlobalVariables() {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  const globals = useQuery({
    queryKey: ["environments", token, "globals"],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/variables", { params: { path: { token } } })),
  });

  if (globals.isPending) return <Spinner label="Carregando variáveis globais" />;
  if (globals.isError) return <ErrorBanner message={messageOf(globals.error)} />;

  return (
    <VariableSetForm
            idPrefix="globals"
      initialRows={toRows(globals.data.variables)}
      saveLabel="Salvar globais"
      onSave={async ({ variables }) => {
        const saved = unwrap(await api.PUT("/api/workspaces/{token}/variables", { params: { path: { token } }, body: { variables } }));
        queryClient.setQueryData(["environments", token, "globals"], saved);
        return saved.variables;
      }}
    />
  );
}

type SaveInput = { name: string; variables: ReturnType<typeof toDtos> };

/** Shared form for the globals and for one environment (with a name). */
function VariableSetForm({
  idPrefix,
  initialName,
  initialRows,
  saveLabel,
  onSave,
  extraActions,
}: {
  idPrefix: string;
  initialName?: string;
  initialRows: VariableRow[];
  saveLabel: string;
  onSave: (input: SaveInput) => Promise<SaveInput["variables"]>;
  extraActions?: ReactNode;
}) {
  const [name, setName] = useState(initialName ?? "");
  const [rows, setRows] = useState(initialRows);
  const [saved, setSaved] = useState(false);
  const save = useMutation({
    mutationFn: onSave,
    onSuccess: (variables) => {
      setRows(toRows(variables));
      setSaved(true);
    },
  });
  const hasDuplicates = duplicateNames(rows).size > 0;
  const withName = initialName !== undefined;

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (hasDuplicates) return;
    setSaved(false);
    save.mutate({ name: name.trim(), variables: toDtos(rows) });
  };

  const nameError = fieldError(save.error, "name") ?? (save.error instanceof ApiError && save.error.status === 409 ? messageOf(save.error) : undefined);

  return (
    <form onSubmit={submit} className="flex flex-col gap-4" aria-label={withName ? `Environment ${initialName}` : "Variáveis globais"}>
      {withName && (
        <Field id={`${idPrefix}-env-name`} label="Nome do environment" error={nameError}>
          <Input
            id={`${idPrefix}-env-name`}
            value={name}
            required
            aria-invalid={nameError ? true : undefined}
            aria-describedby={nameError ? `${idPrefix}-env-name-error` : undefined}
            onChange={(event) => setName(event.target.value)}
          />
        </Field>
      )}
      <VariablesEditor idPrefix={idPrefix} rows={rows} onChange={(next) => { setRows(next); setSaved(false); }} />
      {save.isError && !nameError && <ErrorBanner message={messageOf(save.error)} />}
      {hasDuplicates && <ErrorBanner message="Há variáveis com o mesmo nome. Os nomes precisam ser únicos." />}
      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" busy={save.isPending} disabled={hasDuplicates}>
          {saveLabel}
        </Button>
        {extraActions}
        {saved && !save.isPending && (
          <span role="status" className="text-sm text-success">
            Salvo.
          </span>
        )}
      </div>
    </form>
  );
}

function EnvironmentEditor({ id, onDeleted }: { id: string; onDeleted: () => void }) {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  const environment = useQuery({
    queryKey: ["environments", token, "detail", id],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/environments/{id}", { params: { path: { token, id } } })),
  });
  const remove = useMutation({
    mutationFn: async () => unwrap(await api.DELETE("/api/workspaces/{token}/environments/{id}", { params: { path: { token, id } } })),
    onSuccess: async () => {
      queryClient.removeQueries({ queryKey: ["environments", token, "detail", id] });
      await queryClient.invalidateQueries({ queryKey: ["environments", token, "list"] });
      onDeleted();
    },
  });

  if (environment.isPending) return <Spinner label="Carregando environment" />;
  if (environment.isError) return <ErrorBanner message={messageOf(environment.error)} />;

  return (
    <div className="flex flex-col gap-3">
      <VariableSetForm
        idPrefix={`env-${id}`}
        initialName={environment.data.name}
        initialRows={toRows(environment.data.variables)}
        saveLabel="Salvar environment"
        onSave={async (body) => {
          const saved = unwrap(await api.PUT("/api/workspaces/{token}/environments/{id}", { params: { path: { token, id } }, body }));
          queryClient.setQueryData(["environments", token, "detail", id], saved);
          await queryClient.invalidateQueries({ queryKey: ["environments", token, "list"] });
          return saved.variables;
        }}
        extraActions={
          <Button
            variant="danger"
            busy={remove.isPending}
            onClick={() => {
              if (window.confirm(`Excluir o environment "${environment.data.name}"?`)) remove.mutate();
            }}
          >
            Excluir
          </Button>
        }
      />
      {remove.isError && <ErrorBanner message={messageOf(remove.error)} />}
    </div>
  );
}

function CreateEnvironment({ onCreated }: { onCreated: (id: string) => void }) {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  const [name, setName] = useState("");
  const create = useMutation({
    mutationFn: async () =>
      unwrap(await api.POST("/api/workspaces/{token}/environments", { params: { path: { token } }, body: { name: name.trim(), variables: [] } })),
    onSuccess: async (created) => {
      setName("");
      await queryClient.invalidateQueries({ queryKey: ["environments", token, "list"] });
      onCreated(created.id);
    },
  });
  const error = create.isError ? (fieldError(create.error, "name") ?? messageOf(create.error)) : undefined;

  return (
    <form
      className="flex items-end gap-2"
      onSubmit={(event) => {
        event.preventDefault();
        create.mutate();
      }}
    >
      <div className="flex-1">
        <Field id="new-env-name" label="Novo environment" error={error}>
          <Input
            id="new-env-name"
            value={name}
            required
            placeholder="staging"
            aria-invalid={error ? true : undefined}
            aria-describedby={error ? "new-env-name-error" : undefined}
            onChange={(event) => setName(event.target.value)}
          />
        </Field>
      </div>
      <Button type="submit" busy={create.isPending} className={error ? "mb-5" : undefined}>
        Criar
      </Button>
    </form>
  );
}

function Environments() {
  const { token } = useWorkspace();
  const [selected, setSelected] = useState<string | null>(null);
  const list = useQuery({
    queryKey: ["environments", token, "list"],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/environments", { params: { path: { token } } })).items,
  });

  return (
    <div className="p-8">
      <PageHeader
        title="Environments"
        description="Variáveis usadas como {{nome}} nas requisições. As do environment escolhido sobrescrevem as globais; secretas aparecem como ***."
      />
      <div className="grid gap-6 xl:grid-cols-2">
        <Card>
          <h2 className="mb-4 font-semibold">Variáveis globais</h2>
          <GlobalVariables />
        </Card>
        <Card>
          <h2 className="mb-4 font-semibold">Environments</h2>
          <CreateEnvironment onCreated={setSelected} />
          <div className="mt-4">
            {list.isPending && <Spinner label="Carregando environments" />}
            {list.isError && <ErrorBanner message={messageOf(list.error)} />}
            {list.data?.length === 0 && <EmptyState title="Nenhum environment" description="Crie um, como staging ou produção, para trocar variáveis de uma vez." />}
            {list.data && list.data.length > 0 && (
              <ul className="flex flex-col gap-1" aria-label="Lista de environments">
                {list.data.map((environment) => (
                  <li key={environment.id}>
                    <button
                      type="button"
                      aria-current={selected === environment.id || undefined}
                      onClick={() => setSelected(environment.id)}
                      className={cn(
                        "flex w-full items-center justify-between rounded-md px-3 py-2 text-left text-sm hover:bg-surface-muted",
                        selected === environment.id && "bg-surface-muted font-medium",
                      )}
                    >
                      <span>{environment.name}</span>
                      <Badge>{environment.variableCount} variáveis</Badge>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </Card>
      </div>
      {selected && (
        <Card className="mt-6">
          <h2 className="mb-4 font-semibold">Editar environment</h2>
          <EnvironmentEditor key={selected} id={selected} onDeleted={() => setSelected(null)} />
        </Card>
      )}
    </div>
  );
}

export const feature: FeatureDefinition = {
  id: "environments",
  label: "Environments",
  icon: Layers,
  order: 20,
  component: Environments,
};
