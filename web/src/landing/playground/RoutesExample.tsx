import { useMemo, useState } from "react";
import { CodeEditor } from "../lib/parts";
import { parsePattern, pickRule, reason, type Rule } from "../lib/routes";

export const routesDefault = `[
  { "method": "GET", "path": "/pedidos/{id}" },
  { "method": "GET", "path": "/pedidos/especial" },
  { "method": "ANY", "path": "/pedidos/*" },
  { "method": "GET", "path": "/pedidos/{id}", "priority": 1 }
]`;

const methods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

function parse(source: string): Rule[] | string {
  try {
    const raw = JSON.parse(source) as unknown;
    if (!Array.isArray(raw)) return "As regras precisam estar numa lista [ … ].";
    return raw.map((entry, index) => {
      const item = entry as { method?: string; path?: string; priority?: number; conditions?: number };
      return { id: String(index + 1), method: (item.method ?? "GET").toUpperCase(), path: item.path ?? "/", priority: item.priority ?? 0, conditions: item.conditions ?? 0 };
    });
  } catch (error) {
    return `JSON inválido: ${(error as Error).message}`;
  }
}

/** Which mock rule answers? Live, with the same specificity order the API uses. */
export function RoutesExample({ source, onSource }: { source: string; onSource: (value: string) => void }) {
  const [method, setMethod] = useState("GET");
  const [path, setPath] = useState("/pedidos/especial");
  const rules = useMemo(() => parse(source), [source]);
  const result = typeof rules === "string" ? null : pickRule(rules, method, path);
  const winner = result?.match?.rule;

  return (
    <>
      <div className="rf-pane">
        <div className="rf-pane-bar">
          <span className="rf-file">regras.json</span>
          <span className="rf-hint-inline">a mais específica responde</span>
        </div>
        <CodeEditor value={source} onChange={onSource} language="json" label="Regras do mock" />
      </div>

      <div className="rf-pane rf-preview">
        <div className="rf-pane-bar">
          <label className="rf-inline-field rf-grow">
            <select aria-label="Método da chamada" value={method} onChange={(event) => setMethod(event.target.value)}>
              {methods.map((item) => (
                <option key={item}>{item}</option>
              ))}
            </select>
            <input aria-label="Caminho da chamada" value={path} onChange={(event) => setPath(event.target.value)} spellCheck={false} />
          </label>
        </div>
        <div className="rf-preview-body" aria-live="polite">
          {typeof rules === "string" && <p role="alert" className="rf-error">{rules}</p>}
          {typeof rules !== "string" && (
            <ol className="rf-ranking" aria-label="Regras em ordem de preferência">
              {rules.map((rule) => {
                const invalid = parsePattern(rule.path);
                const candidate = result?.candidates.includes(rule);
                return (
                  <li key={rule.id} className={rule === winner ? "rf-rank rf-rank-win" : candidate ? "rf-rank" : "rf-rank rf-rank-out"}>
                    <span className="tok-method">{rule.method}</span>
                    <code>{rule.path}</code>
                    <span className="rf-rank-why">
                      {typeof invalid === "string"
                        ? `padrão inválido: ${invalid}`
                        : rule === winner
                          ? "responde"
                          : candidate && winner
                            ? `também casa, mas a vencedora ${reason(winner, rule)}`
                            : "não casa"}
                    </span>
                  </li>
                );
              })}
            </ol>
          )}
          {result && !winner && <p className="rf-note">Nenhuma regra casa: o mock responde 404 com <code>no_mock_matched</code>.</p>}
        </div>
      </div>
    </>
  );
}
