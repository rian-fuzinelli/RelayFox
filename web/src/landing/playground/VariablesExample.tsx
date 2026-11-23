import { useMemo, useState } from "react";
import { Highlighted } from "../lib/highlight";
import { CodeEditor } from "../lib/parts";
import { resolve, type Variable } from "../lib/template";

export const variablesDefault = `{
  "baseUrl": "https://api.staging.loja.dev",
  "pedidoId": "4821",
  "token": { "value": "sk_test_8Hq2mZ0x", "secret": true }
}`;

function parse(source: string): Map<string, Variable> | string {
  try {
    const raw = JSON.parse(source) as Record<string, unknown>;
    const map = new Map<string, Variable>();
    for (const [name, entry] of Object.entries(raw)) {
      if (typeof entry === "string") map.set(name.toLowerCase(), { value: entry });
      else if (entry && typeof entry === "object" && "value" in entry) {
        const variable = entry as { value: unknown; secret?: unknown };
        map.set(name.toLowerCase(), { value: String(variable.value), secret: variable.secret === true });
      }
    }

    return map;
  } catch (error) {
    return `JSON inválido: ${(error as Error).message}`;
  }
}

/** Shows the two views RelayFox keeps of every request: what is sent, and what history stores. */
export function VariablesExample({ source, onSource }: { source: string; onSource: (value: string) => void }) {
  const [request, setRequest] = useState("GET {{baseUrl}}/pedidos/{{pedidoId}}\nAuthorization: Bearer {{token}}\nX-Loja: {{loja}}");
  const variables = useMemo(() => parse(source), [source]);
  const result = typeof variables === "string" ? null : resolve(request, (name) => variables.get(name.toLowerCase()));

  return (
    <>
      <div className="rf-pane">
        <div className="rf-pane-bar">
          <span className="rf-file">staging.env.json</span>
          <span className="rf-hint-inline">“secret”: true esconde o valor</span>
        </div>
        <CodeEditor value={source} onChange={onSource} language="json" label="Variáveis do environment" minRows={6} />
        <div className="rf-pane-bar rf-pane-bar-split">
          <span className="rf-file">request.http</span>
        </div>
        <CodeEditor value={request} onChange={setRequest} language="http" label="Request com variáveis" minRows={3} />
      </div>

      <div className="rf-pane rf-preview">
        <div className="rf-pane-bar">
          <span className="rf-file">resolvido</span>
          <span className="rf-hint-inline">atualiza a cada tecla</span>
        </div>
        <div className="rf-preview-body" aria-live="polite">
          {typeof variables === "string" && <p role="alert" className="rf-error">{variables}</p>}
          {result && (
            <>
              <p className="rf-caption">O que vai para o servidor</p>
              <pre className="rf-sheet">
                <Highlighted code={result.text} language="http" />
              </pre>
              <p className="rf-caption">O que fica no histórico</p>
              <pre className="rf-sheet">
                <Highlighted code={result.masked} language="http" />
              </pre>
              {result.missing.length > 0 && (
                <p className="rf-note">
                  Faltam valores para {result.missing.map((name) => <code key={name}>{name}</code>)}. O RelayFox não envia um request assim: ele devolve um erro dizendo quais faltam.
                </p>
              )}
            </>
          )}
        </div>
      </div>
    </>
  );
}
