import { useState, type FormEvent } from "react";
import { ApiError, fieldError, messageOf } from "@/api/errors";
import { Button, Card, ErrorBanner, Field, Input } from "@/ui";
import { parseLines, single, toLines, type Rule, type RuleBody } from "./api";

export const METHODS = ["ANY", "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"] as const;

const textarea = "min-h-20 w-full rounded-md border border-border bg-surface px-3 py-2 font-mono text-sm text-fg aria-[invalid=true]:border-danger";
const select = "h-9 rounded-md border border-border bg-surface px-2 text-sm";

type FormState = {
  name: string;
  enabled: boolean;
  method: string;
  path: string;
  headerConditions: string;
  queryConditions: string;
  status: string;
  responseHeaders: string;
  body: string;
  bodyEncoding: "text" | "base64";
  contentType: string;
  delayMs: string;
  priority: string;
};

function initialState(rule?: Rule): FormState {
  return {
    name: rule?.name ?? "",
    enabled: rule?.enabled ?? true,
    method: rule?.method ?? "GET",
    path: rule?.path ?? "/",
    headerConditions: toLines(rule?.conditions.headers),
    queryConditions: toLines(rule?.conditions.query),
    status: rule?.response.status ?? "200",
    responseHeaders: toLines(rule?.response.headers),
    body: rule?.response.body ?? "",
    bodyEncoding: rule?.response.bodyEncoding === "base64" ? "base64" : "text",
    contentType: rule?.response.contentType ?? "application/json",
    delayMs: String(rule?.delayMs ?? 0),
    priority: String(rule?.priority ?? 0),
  };
}

function toBody(state: FormState): RuleBody {
  const headers = parseLines(state.responseHeaders);
  return {
    name: state.name.trim(),
    enabled: state.enabled,
    method: state.method,
    path: state.path.trim(),
    conditions: { headers: single(parseLines(state.headerConditions)), query: single(parseLines(state.queryConditions)) },
    response: {
      status: state.status.trim(),
      headers: Object.keys(headers).length ? headers : null,
      body: state.body === "" ? null : state.body,
      bodyEncoding: state.bodyEncoding,
      contentType: state.contentType.trim() || null,
    },
    delayMs: Number(state.delayMs) || 0,
    priority: Number(state.priority) || 0,
  };
}

/** Which field an API validation error belongs to (the API reports these by code, not by field). */
function errorFor(error: unknown, field: "name" | "path" | "headers" | "status" | "body" | "delayMs" | "priority" | "method"): string | undefined {
  if (!(error instanceof ApiError)) return undefined;
  if (field === "path" && error.code === "mocks.invalid_pattern") return error.message;
  if (field === "headers" && error.code === "mocks.forbidden_response_header") return error.message;
  return fieldError(error, field) ?? fieldError(error, `response.${field}`);
}

export function RuleForm({
  rule,
  busy,
  error,
  onSubmit,
  onCancel,
}: {
  rule?: Rule;
  busy: boolean;
  error: unknown;
  onSubmit: (body: RuleBody) => void;
  onCancel: () => void;
}) {
  const [state, setState] = useState(() => initialState(rule));
  const set = <K extends keyof FormState>(key: K, value: FormState[K]) => setState((s) => ({ ...s, [key]: value }));
  const prefix = rule ? `rule-${rule.id}` : "rule-new";
  const id = (name: string) => `${prefix}-${name}`;
  const err = (field: Parameters<typeof errorFor>[1]) => errorFor(error, field);
  const shownInline = (["name", "path", "headers", "status", "body", "delayMs", "priority", "method"] as const).some((f) => err(f));

  function submit(event: FormEvent) {
    event.preventDefault();
    onSubmit(toBody(state));
  }

  const invalid = (field: Parameters<typeof errorFor>[1]) =>
    err(field) ? { "aria-invalid": true, "aria-describedby": `${id(field)}-error` } : {};

  return (
    <Card>
      <form onSubmit={submit} aria-label={rule ? `Editar regra ${rule.name}` : "Nova regra"} className="flex flex-col gap-4">
        <h3 className="font-semibold">{rule ? `Editar “${rule.name}”` : "Nova regra"}</h3>
        <div className="grid gap-4 md:grid-cols-[2fr_auto_3fr]">
          <Field id={id("name")} label="Nome" error={err("name")}>
            <Input id={id("name")} value={state.name} onChange={(e) => set("name", e.target.value)} required maxLength={200} {...invalid("name")} />
          </Field>
          <Field id={id("method")} label="Método" error={err("method")}>
            <select id={id("method")} className={select} value={state.method} onChange={(e) => set("method", e.target.value)}>
              {METHODS.map((m) => <option key={m} value={m}>{m}</option>)}
            </select>
          </Field>
          <Field id={id("path")} label="Caminho (ex.: /orders/{id})" error={err("path")}>
            <Input id={id("path")} className="font-mono" value={state.path} onChange={(e) => set("path", e.target.value)} required {...invalid("path")} />
          </Field>
        </div>
        <div className="grid gap-4 md:grid-cols-2">
          <Field id={id("hcond")} label="Condição: headers (Nome: valor, um por linha)">
            <textarea id={id("hcond")} className={textarea} value={state.headerConditions} onChange={(e) => set("headerConditions", e.target.value)} placeholder="X-Scenario: paid" />
          </Field>
          <Field id={id("qcond")} label="Condição: query (nome: valor, um por linha)">
            <textarea id={id("qcond")} className={textarea} value={state.queryConditions} onChange={(e) => set("queryConditions", e.target.value)} placeholder="status: open" />
          </Field>
        </div>
        <fieldset className="flex flex-col gap-4 rounded-md border border-border p-4">
          <legend className="px-1 text-sm font-medium">Resposta</legend>
          <div className="grid gap-4 md:grid-cols-3">
            <Field id={id("status")} label="Status (aceita template)" error={err("status")}>
              <Input id={id("status")} className="font-mono" value={state.status} onChange={(e) => set("status", e.target.value)} required {...invalid("status")} />
            </Field>
            <Field id={id("ctype")} label="Content-Type">
              <Input id={id("ctype")} className="font-mono" value={state.contentType} onChange={(e) => set("contentType", e.target.value)} />
            </Field>
            <Field id={id("encoding")} label="Codificação do body">
              <select id={id("encoding")} className={select} value={state.bodyEncoding} onChange={(e) => set("bodyEncoding", e.target.value as "text" | "base64")}>
                <option value="text">Texto</option>
                <option value="base64">Base64 (binário)</option>
              </select>
            </Field>
          </div>
          <Field id={id("headers")} label="Headers da resposta (Nome: valor, um por linha)" error={err("headers")}>
            <textarea id={id("headers")} className={textarea} value={state.responseHeaders} onChange={(e) => set("responseHeaders", e.target.value)} placeholder="X-Request-Id: {{request.header.X-Request-Id}}" {...invalid("headers")} />
          </Field>
          <Field id={id("body")} label="Body" error={err("body")}>
            <textarea id={id("body")} className={`${textarea} min-h-32`} value={state.body} onChange={(e) => set("body", e.target.value)} placeholder={'{"id":"{{request.path.id}}"}'} {...invalid("body")} />
          </Field>
        </fieldset>
        <div className="flex flex-wrap items-end gap-4">
          <Field id={id("delay")} label="Atraso (ms)" error={err("delayMs")}>
            <Input id={id("delay")} type="number" min={0} className="w-32" value={state.delayMs} onChange={(e) => set("delayMs", e.target.value)} />
          </Field>
          <Field id={id("priority")} label="Prioridade (menor vence)" error={err("priority")}>
            <Input id={id("priority")} type="number" className="w-32" value={state.priority} onChange={(e) => set("priority", e.target.value)} />
          </Field>
          <label className="flex h-9 items-center gap-2 text-sm">
            <input type="checkbox" checked={state.enabled} onChange={(e) => set("enabled", e.target.checked)} /> Ativa
          </label>
          <div className="ml-auto flex gap-2">
            <Button variant="ghost" onClick={onCancel}>Cancelar</Button>
            <Button type="submit" busy={busy}>{rule ? "Salvar regra" : "Criar regra"}</Button>
          </div>
        </div>
        {error != null && !shownInline && <ErrorBanner message={messageOf(error)} />}
      </form>
    </Card>
  );
}
