import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import { fieldError, messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { CopyButton } from "./CopyButton";
import { useEnvironments, useMocks, useMocksMutation } from "./api";

export function EnvironmentSelect({ id, value, onChange }: { id: string; value: string; onChange: (value: string) => void }) {
  const environments = useEnvironments();
  return (
    <Field id={id} label="Environment" error={environments.isError ? `Não foi possível listar: ${messageOf(environments.error)}` : undefined}>
      <select id={id} value={value} onChange={(e) => onChange(e.target.value)} className="h-9 rounded-md border border-border bg-surface px-2 text-sm">
        <option value="">Nenhum</option>
        {value && !environments.data?.some((env) => env.name === value) && <option value={value}>{value}</option>}
        {environments.data?.map((env) => (
          <option key={env.id} value={env.name}>{env.name}</option>
        ))}
      </select>
    </Field>
  );
}

export function MocksList() {
  const { token } = useWorkspace();
  const mocks = useMocks();
  const [name, setName] = useState("");
  const [environment, setEnvironment] = useState("");
  const create = useMocksMutation(async (t, body: { name: string; environment: string | null }) =>
    unwrap(await api.POST("/api/workspaces/{token}/mocks", { params: { path: { token: t } }, body })),
  );

  function submit(event: FormEvent) {
    event.preventDefault();
    create.mutate({ name: name.trim(), environment: environment || null }, { onSuccess: () => setName("") });
  }

  return (
    <div className="p-8">
      <PageHeader title="Mock Server" description="Respostas simuladas numa URL pública, com regras por método, caminho e condições." />
      <Card className="mb-6">
        <form onSubmit={submit} aria-label="Novo mock server" className="flex flex-wrap items-end gap-3">
          <div className="min-w-64 flex-1">
            <Field id="mock-name" label="Nome do novo mock server" error={fieldError(create.error, "name")}>
              <Input id="mock-name" value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
            </Field>
          </div>
          <EnvironmentSelect id="mock-env" value={environment} onChange={setEnvironment} />
          <Button type="submit" busy={create.isPending} disabled={!name.trim()}>Criar mock server</Button>
        </form>
        {create.isError && !fieldError(create.error, "name") && <div className="mt-3"><ErrorBanner message={messageOf(create.error)} /></div>}
      </Card>

      {mocks.isPending && <Spinner />}
      {mocks.isError && <ErrorBanner message={messageOf(mocks.error)} />}
      {mocks.data?.length === 0 && <EmptyState title="Nenhum mock server ainda" description="Crie o primeiro acima." />}
      {mocks.data && mocks.data.length > 0 && (
        <ul className="divide-y divide-border rounded-lg border border-border bg-surface">
          {mocks.data.map((mock) => (
            <li key={mock.id} className="flex flex-wrap items-center gap-3 px-4 py-3">
              <Link to={`/w/${token}/mocks/${mock.id}`} className="font-medium hover:underline">{mock.name}</Link>
              {mock.environment && <Badge tone="accent">{mock.environment}</Badge>}
              <span className="text-sm text-fg-muted">{mock.ruleCount} regras</span>
              <span className="ml-auto flex items-center gap-1 font-mono text-xs text-fg-muted">
                {mock.url} <CopyButton value={mock.url} label={`Copiar URL de ${mock.name}`} />
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
