import { useEffect, useMemo, useRef, useState } from "react";
import { Highlighted } from "../lib/highlight";
import { CodeEditor } from "../lib/parts";
import { pickRule } from "../lib/routes";
import { resolve } from "../lib/template";

export const mockDefault = `{
  "method": "GET",
  "path": "/pedidos/{id}",
  "status": "200",
  "delayMs": 600,
  "body": {
    "id": "{{request.path.id}}",
    "status": "pago",
    "cliente": "{{request.query.cliente}}",
    "frete": "{{frete}}"
  }
}`;

type MockRule = { method?: string; path?: string; status?: string; delayMs?: number; body?: unknown };
type Response = { status: number; body: string; missing: string[]; matched: boolean; note?: string };

function parse(source: string): MockRule | string {
  try {
    const rule = JSON.parse(source) as MockRule;
    return typeof rule === "object" && rule !== null ? rule : "A regra precisa ser um objeto JSON.";
  } catch (error) {
    return `JSON inválido: ${(error as Error).message}`;
  }
}

/** The mock rule is evaluated in the browser with the same template and route rules as the API. */
export function MockExample({ source, onSource, sendSignal }: { source: string; onSource: (value: string) => void; sendSignal: number }) {
  const [request, setRequest] = useState("/pedidos/42?cliente=ana");
  const [pending, setPending] = useState<number | null>(null);
  const [response, setResponse] = useState<Response | null>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const rule = useMemo(() => parse(source), [source]);

  function evaluate(): Response | string {
    if (typeof rule === "string") return rule;
    const method = (rule.method ?? "GET").toUpperCase();
    const { match } = pickRule([{ id: "r", method, path: rule.path ?? "/", priority: 0, conditions: 0 }], method, request);
    if (!match) return { status: 404, body: JSON.stringify({ error: "no_mock_matched", method, path: request.split("?")[0] }, null, 2), missing: [], matched: false };

    const query = new URLSearchParams(request.split("?")[1] ?? "");
    const lookup = (name: string) => {
      if (name.startsWith("request.path.")) {
        const key = name.slice("request.path.".length);
        const value = key === "*" ? match.wildcard : match.params[key];
        return value == null ? undefined : { value };
      }

      if (name.startsWith("request.query.")) {
        const value = query.get(name.slice("request.query.".length));
        return value == null ? undefined : { value };
      }

      if (name === "request.method") return { value: method };
      return undefined;
    };

    const body = resolve(JSON.stringify(rule.body ?? "", null, 2), lookup);
    const statusText = resolve(String(rule.status ?? "200"), lookup).text;
    const status = Number(statusText);
    const valid = Number.isInteger(status) && status >= 100 && status <= 599;
    return {
      status: valid ? status : 500,
      body: body.text,
      missing: body.missing,
      matched: true,
      note: valid ? undefined : `"${statusText}" não é um status válido; o mock responde 500`,
    };
  }

  function call() {
    if (timer.current) clearTimeout(timer.current);
    const result = evaluate();
    if (typeof result === "string") {
      setResponse({ status: 0, body: result, missing: [], matched: false });
      return;
    }

    const delay = typeof rule === "string" ? 0 : Math.min(Math.max(Number(rule.delayMs) || 0, 0), 5000);
    setResponse(null);
    setPending(delay);
    timer.current = setTimeout(() => {
      setPending(null);
      setResponse(result);
    }, delay);
  }

  useEffect(() => {
    if (sendSignal > 0) call();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sendSignal]);

  useEffect(() => () => {
    if (timer.current) clearTimeout(timer.current);
  }, []);

  return (
    <>
      <div className="rf-pane">
        <div className="rf-pane-bar">
          <span className="rf-file">regra.json</span>
          <span className="rf-hint-inline">{typeof rule === "string" ? "corrija o JSON" : "a regra vale assim que você digita"}</span>
        </div>
        <CodeEditor value={source} onChange={onSource} language="json" label="Regra do mock" />
      </div>

      <div className="rf-pane rf-preview">
        <div className="rf-pane-bar">
          <label className="rf-inline-field rf-grow">
            <span>{typeof rule === "string" ? "GET" : (rule.method ?? "GET").toUpperCase()}</span>
            <input aria-label="Caminho chamado no mock" value={request} onChange={(event) => setRequest(event.target.value)} spellCheck={false} />
          </label>
        </div>
        <div className="rf-preview-body" aria-live="polite">
          {typeof rule === "string" && <p role="alert" className="rf-error">{rule}</p>}
          {pending !== null && <p className="rf-waiting">Segurando a resposta por {pending} ms, como a regra pede…</p>}
          {pending === null && !response && <p className="rf-waiting">Clique em Enviar para chamar o mock.</p>}
          {response && response.status > 0 && (
            <div className="rf-response">
              <p className="rf-response-status">
                <span className={response.status < 400 ? "rf-ok" : "rf-bad"}>{response.status}</span>
                <span>X-RelayFox-Mock: {response.matched ? "matched" : "unmatched"}</span>
              </p>
              <pre>
                <Highlighted code={response.body} language="json" />
              </pre>
              {response.note && <p className="rf-note">{response.note}</p>}
              {response.missing.length > 0 && (
                <p className="rf-note">
                  Sem valor, ficou como está: {response.missing.map((name) => <code key={name}>{`{{${name}}}`}</code>)}
                </p>
              )}
            </div>
          )}
        </div>
      </div>
    </>
  );
}
