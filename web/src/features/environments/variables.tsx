import { Plus, Trash2 } from "lucide-react";
import type { Schemas } from "@/api/client";
import { Button, Input } from "@/ui";

type VariableDto = Schemas["VariableDto"];

/** One editable row. `storedSecret` means the API already holds a secret value we never see. */
export type VariableRow = { key: number; name: string; value: string; secret: boolean; storedSecret: boolean };

let nextKey = 1;

export function newRow(): VariableRow {
  return { key: nextKey++, name: "", value: "", secret: false, storedSecret: false };
}

/** API → rows. A secret arrives as "***": we keep the input empty and remember a value exists. */
export function toRows(variables: VariableDto[]): VariableRow[] {
  return variables.map((variable) => ({
    key: nextKey++,
    name: variable.name,
    value: variable.secret ? "" : (variable.value ?? ""),
    secret: variable.secret,
    storedSecret: variable.secret,
  }));
}

/** Rows → API. An untouched stored secret goes as `value: null`, which tells the API to keep it. */
export function toDtos(rows: VariableRow[]): VariableDto[] {
  return rows
    .filter((row) => row.name.trim() !== "" || row.value !== "")
    .map((row) => ({
      name: row.name.trim(),
      value: row.secret && row.storedSecret && row.value === "" ? null : row.value,
      secret: row.secret,
    }));
}

/** Names that appear more than once (case-insensitive), so the form can flag them before the API does. */
export function duplicateNames(rows: VariableRow[]): Set<string> {
  const seen = new Map<string, number>();
  for (const row of rows) {
    const name = row.name.trim().toLowerCase();
    if (name) seen.set(name, (seen.get(name) ?? 0) + 1);
  }
  return new Set([...seen].filter(([, count]) => count > 1).map(([name]) => name));
}

export function VariablesEditor({ idPrefix, rows, onChange }: { idPrefix: string; rows: VariableRow[]; onChange: (rows: VariableRow[]) => void }) {
  const duplicates = duplicateNames(rows);
  const update = (key: number, patch: Partial<VariableRow>) => onChange(rows.map((row) => (row.key === key ? { ...row, ...patch } : row)));

  return (
    <div className="flex flex-col gap-2">
      {rows.length === 0 ? (
        <p className="text-sm text-fg-muted">Nenhuma variável. Adicione uma abaixo.</p>
      ) : (
        <table className="w-full text-sm">
          <thead>
            <tr className="text-left text-fg-muted">
              <th className="pb-1 font-medium">Nome</th>
              <th className="pb-1 font-medium">Valor</th>
              <th className="pb-1 text-center font-medium">Secreta</th>
              <th className="pb-1"><span className="sr-only">Ações</span></th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row, index) => {
              const duplicate = duplicates.has(row.name.trim().toLowerCase());
              const nameId = `${idPrefix}-name-${row.key}`;
              return (
                <tr key={row.key} className="align-top">
                  <td className="py-1 pr-2">
                    <Input
                      id={nameId}
                      aria-label={`Nome da variável ${index + 1}`}
                      value={row.name}
                      aria-invalid={duplicate || undefined}
                      aria-describedby={duplicate ? `${nameId}-error` : undefined}
                      onChange={(event) => update(row.key, { name: event.target.value })}
                      placeholder="baseUrl"
                    />
                    {duplicate && (
                      <p id={`${nameId}-error`} className="mt-1 text-xs text-danger">
                        Nome repetido.
                      </p>
                    )}
                  </td>
                  <td className="py-1 pr-2">
                    <Input
                      aria-label={`Valor da variável ${index + 1}`}
                      type={row.secret ? "password" : "text"}
                      autoComplete="off"
                      value={row.value}
                      placeholder={row.storedSecret ? "*** (mantém o valor atual)" : ""}
                      onChange={(event) => update(row.key, { value: event.target.value })}
                    />
                  </td>
                  <td className="py-1 text-center">
                    <input
                      type="checkbox"
                      className="mt-2.5 size-4 accent-accent"
                      aria-label={`Variável ${index + 1} é secreta`}
                      checked={row.secret}
                      onChange={(event) => update(row.key, { secret: event.target.checked })}
                    />
                  </td>
                  <td className="py-1 pl-1">
                    <Button variant="ghost" aria-label={`Remover variável ${index + 1}`} onClick={() => onChange(rows.filter((other) => other.key !== row.key))}>
                      <Trash2 className="size-4" aria-hidden />
                    </Button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
      <div>
        <Button variant="secondary" onClick={() => onChange([...rows, newRow()])}>
          <Plus className="size-4" aria-hidden /> Adicionar variável
        </Button>
      </div>
    </div>
  );
}
