import { Plus, Trash2 } from "lucide-react";
import { useState, type FormEvent } from "react";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Button, Card, ErrorBanner, Input, Spinner } from "@/ui";
import { useCollectionsMutation, useVariables, type Variable } from "./api";

/** A row being edited. For a stored secret, `value` stays null until the user types a new one (null keeps it). */
type Row = { key: number; name: string; value: string | null; secret: boolean; storedSecret: boolean };

let nextKey = 0;
const toRows = (variables: Variable[]): Row[] =>
  variables.map((v) => ({ key: nextKey++, name: v.name, value: v.secret ? null : (v.value ?? ""), secret: v.secret, storedSecret: v.secret }));

export function VariablesEditor({ collectionId }: { collectionId: string }) {
  const variables = useVariables(collectionId);
  if (variables.isPending) return <Spinner label="Carregando as variáveis" />;
  if (variables.isError) return <ErrorBanner message={messageOf(variables.error)} />;
  return <Editor key={variables.data.updatedAt ?? "new"} collectionId={collectionId} initial={toRows(variables.data.variables)} />;
}

function Editor({ collectionId, initial }: { collectionId: string; initial: Row[] }) {
  const [rows, setRows] = useState(initial);
  const [saved, setSaved] = useState(false);
  const save = useCollectionsMutation(async (token, body: Variable[]) =>
    unwrap(
      await api.PUT("/api/workspaces/{token}/collections/{id}/variables", {
        params: { path: { token, id: collectionId } },
        body: { variables: body },
      }),
    ),
  );

  function update(key: number, patch: Partial<Row>) {
    setSaved(false);
    setRows((current) => current.map((row) => (row.key === key ? { ...row, ...patch } : row)));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const body = rows
      .filter((row) => row.name.trim())
      .map((row) => ({ name: row.name.trim(), secret: row.secret, value: row.secret && row.storedSecret && !row.value ? null : (row.value ?? "") }));
    save.mutate(body, { onSuccess: () => setSaved(true) });
  }

  return (
    <Card>
      <form onSubmit={submit} aria-label="Variáveis da collection" className="flex flex-col gap-3">
        <p className="text-sm text-fg-muted">
          Use <code className="font-mono">{"{{nome}}"}</code> nos requests da collection. Valores secretos nunca voltam da API; deixe o campo vazio para manter o valor atual.
        </p>
        {rows.length === 0 && <p className="text-sm text-fg-muted">Nenhuma variável.</p>}
        {rows.map((row, index) => (
          <div key={row.key} className="grid grid-cols-[1fr_1.5fr_auto_auto] items-center gap-2">
            <label htmlFor={`var-name-${row.key}`} className="sr-only">Nome da variável {index + 1}</label>
            <Input id={`var-name-${row.key}`} placeholder="nome" value={row.name} onChange={(e) => update(row.key, { name: e.target.value })} className="font-mono" />
            <label htmlFor={`var-value-${row.key}`} className="sr-only">Valor da variável {index + 1}</label>
            <Input
              id={`var-value-${row.key}`}
              type={row.secret ? "password" : "text"}
              placeholder={row.storedSecret ? "•••••• (mantido)" : "valor"}
              value={row.value ?? ""}
              onChange={(e) => update(row.key, { value: e.target.value })}
              className="font-mono"
              autoComplete="off"
            />
            <label className="flex items-center gap-1.5 text-sm">
              <input type="checkbox" checked={row.secret} onChange={(e) => update(row.key, { secret: e.target.checked })} />
              Secreta
            </label>
            <Button variant="ghost" aria-label={`Remover variável ${row.name || index + 1}`} onClick={() => { setSaved(false); setRows((r) => r.filter((x) => x.key !== row.key)); }}>
              <Trash2 className="size-4" aria-hidden />
            </Button>
          </div>
        ))}
        <div className="flex items-center gap-2">
          <Button variant="secondary" onClick={() => setRows((r) => [...r, { key: nextKey++, name: "", value: "", secret: false, storedSecret: false }])}>
            <Plus className="size-4" aria-hidden /> Adicionar variável
          </Button>
          <Button type="submit" busy={save.isPending}>Salvar variáveis</Button>
          {saved && <span role="status" className="text-sm text-success">Salvo.</span>}
        </div>
        {save.isError && <ErrorBanner message={messageOf(save.error)} />}
      </form>
    </Card>
  );
}
