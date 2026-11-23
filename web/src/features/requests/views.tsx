import { Plus, Trash2 } from "lucide-react";
import type { Schemas } from "@/api/client";
import { Badge, Button, Input } from "@/ui";
import { formatBody, formatBytes, outcomeLabel, pair, statusTone, type Pair } from "./model";

type ExecutionDetail = Schemas["ExecutionDetailResponse"];

/** Editable list of name/value pairs (query params or headers). */
export function PairsEditor({ label, pairs, onChange }: { label: string; pairs: Pair[]; onChange: (pairs: Pair[]) => void }) {
  const update = (key: number, patch: Partial<Pair>) => onChange(pairs.map((item) => (item.key === key ? { ...item, ...patch } : item)));
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-1 text-sm font-medium">{label}</legend>
      {pairs.map((item, index) => (
        <div key={item.key} className="flex gap-2">
          <Input aria-label={`${label}: nome ${index + 1}`} placeholder="nome" value={item.name} onChange={(event) => update(item.key, { name: event.target.value })} />
          <Input aria-label={`${label}: valor ${index + 1}`} placeholder="valor" value={item.value} onChange={(event) => update(item.key, { value: event.target.value })} />
          <Button variant="ghost" aria-label={`Remover ${label.toLowerCase()} ${index + 1}`} onClick={() => onChange(pairs.filter((other) => other.key !== item.key))}>
            <Trash2 className="size-4" aria-hidden />
          </Button>
        </div>
      ))}
      <div>
        <Button variant="secondary" aria-label={`Adicionar ${label.toLowerCase()}`} onClick={() => onChange([...pairs, pair()])}>
          <Plus className="size-4" aria-hidden /> Adicionar
        </Button>
      </div>
    </fieldset>
  );
}

export function HeadersTable({ headers, caption }: { headers: Record<string, string[]>; caption: string }) {
  const rows = Object.entries(headers).flatMap(([name, values]) => values.map((value, index) => ({ name, value, id: `${name}-${index}` })));
  if (rows.length === 0) return <p className="text-sm text-fg-muted">Sem headers.</p>;
  return (
    <table className="w-full text-sm">
      <caption className="sr-only">{caption}</caption>
      <tbody>
        {rows.map((row) => (
          <tr key={row.id} className="border-b border-border last:border-0">
            <th scope="row" className="py-1 pr-4 text-left align-top font-mono font-medium whitespace-nowrap">{row.name}</th>
            <td className="py-1 font-mono break-all">{row.value}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

export function BodyView({ format, body, bodyBase64, label }: { format: Schemas["BodyFormat"]; body: string | null; bodyBase64: string; label: string }) {
  if (format === "empty") return <p className="text-sm text-fg-muted">Sem corpo.</p>;
  const binary = format === "binary";
  return (
    <div>
      <Badge className="mb-2">{binary ? "binário (base64)" : format}</Badge>
      <pre aria-label={label} tabIndex={0} className="max-h-96 overflow-auto rounded-md bg-surface-muted p-3 font-mono text-xs whitespace-pre-wrap break-all">
        {binary ? bodyBase64 : formatBody(format, body)}
      </pre>
    </div>
  );
}

/** Response, redirects and outcome errors of one execution. */
export function ExecutionView({ execution }: { execution: ExecutionDetail }) {
  const { response } = execution;
  return (
    <section aria-label="Resposta" className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        {response ? (
          <Badge tone={statusTone(response.statusCode)} className="text-sm">
            {response.statusCode} {response.reasonPhrase}
          </Badge>
        ) : (
          <Badge tone="danger" className="text-sm">{outcomeLabel(execution.outcome)}</Badge>
        )}
        <span className="text-fg-muted">{execution.durationMs} ms</span>
        {response && <span className="text-fg-muted">{formatBytes(response.sizeBytes)}{response.truncated ? " (truncado)" : ""}</span>}
        {execution.environmentName && <Badge tone="accent">env: {execution.environmentName}</Badge>}
      </div>
      {execution.outcome !== "success" && (
        <div role="alert" className="rounded-md border border-danger/40 bg-danger/10 px-3 py-2 text-sm text-danger">
          <strong className="font-mono">{execution.outcome}</strong>
          {execution.errorMessage && <>: {execution.errorMessage}</>}
        </div>
      )}
      {execution.redirects.length > 0 && (
        <div>
          <h3 className="mb-1 text-sm font-semibold">Redirecionamentos</h3>
          <ol className="flex flex-col gap-1 text-xs font-mono">
            {execution.redirects.map((hop, index) => (
              <li key={index} className="break-all">
                <Badge tone="warning">{hop.statusCode}</Badge> {hop.fromUrl} → {hop.toUrl}
              </li>
            ))}
          </ol>
        </div>
      )}
      {response && (
        <>
          {response.finalUrl && response.finalUrl !== execution.request.url && <p className="text-xs break-all text-fg-muted">URL final: {response.finalUrl}</p>}
          <div>
            <h3 className="mb-1 text-sm font-semibold">Headers da resposta</h3>
            <HeadersTable headers={response.headers} caption="Headers da resposta" />
          </div>
          <div>
            <h3 className="mb-1 text-sm font-semibold">Corpo da resposta</h3>
            <BodyView format={response.bodyFormat} body={response.body} bodyBase64={response.bodyBase64} label="Corpo da resposta" />
          </div>
        </>
      )}
    </section>
  );
}

/** The request as it was sent (resolved, secrets masked). Used by the preview and the history detail. */
export function RequestDetailView({ request, title }: { request: Schemas["RequestDetail"]; title: string }) {
  return (
    <section aria-label={title} className="flex flex-col gap-3">
      <p className="font-mono text-sm break-all">
        <strong>{request.method}</strong> {request.url}
      </p>
      <div>
        <h3 className="mb-1 text-sm font-semibold">Headers</h3>
        <HeadersTable headers={request.headers} caption={`Headers de ${title.toLowerCase()}`} />
      </div>
      <div>
        <h3 className="mb-1 text-sm font-semibold">Corpo</h3>
        <BodyView format={request.bodyFormat} body={request.body} bodyBase64={request.bodyBase64} label={`Corpo de ${title.toLowerCase()}`} />
      </div>
    </section>
  );
}
