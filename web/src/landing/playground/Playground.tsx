import { Mail, RotateCcw, Route, Send, Server, Variable } from "lucide-react";
import { useState } from "react";
import { Tabs } from "../lib/parts";
import { MockExample, mockDefault } from "./MockExample";
import { RoutesExample, routesDefault } from "./RoutesExample";
import { VariablesExample, variablesDefault } from "./VariablesExample";
import { WebhookExample, webhookDefault } from "./WebhookExample";

type ExampleId = "webhook" | "mock" | "variables" | "routes";

const defaults: Record<ExampleId, string> = { webhook: webhookDefault, mock: mockDefault, variables: variablesDefault, routes: routesDefault };
const panelLabels: Record<ExampleId, string> = { webhook: "Webhook ao vivo", mock: "Mock com template", variables: "Variáveis e segredos", routes: "Qual regra responde" };
const sends: Record<ExampleId, boolean> = { webhook: true, mock: true, variables: false, routes: false };

const tabs = [
  { id: "webhook" as const, label: <><Mail className="size-4" aria-hidden /> Webhook ao vivo</> },
  { id: "mock" as const, label: <><Server className="size-4" aria-hidden /> Mock com template</> },
  { id: "variables" as const, label: <><Variable className="size-4" aria-hidden /> Variáveis e segredos</> },
  { id: "routes" as const, label: <><Route className="size-4" aria-hidden /> Qual regra responde</> },
];

/** The hero's working demo: four examples, each editable, each computing its result as you type or send. */
export function Playground() {
  const [active, setActive] = useState<ExampleId>("webhook");
  const [sources, setSources] = useState(defaults);
  const [sendSignal, setSendSignal] = useState(0);
  const source = sources[active];
  const set = (value: string) => setSources((current) => ({ ...current, [active]: value }));

  return (
    <section id="playground" aria-label="Playground" className="rf-envelope">
      <div className="rf-envelope-inner">
        <div className="rf-toolbar">
          <Tabs label="Exemplos" tabs={tabs} value={active} onChange={(id) => { setActive(id); setSendSignal(0); }} />
          <div className="rf-toolbar-actions">
            <button type="button" className="rf-button rf-button-quiet" onClick={() => set(defaults[active])} disabled={source === defaults[active]}>
              <RotateCcw className="size-4" aria-hidden /> Restaurar
            </button>
            {sends[active] && (
              <button type="button" className="rf-button rf-button-primary" onClick={() => setSendSignal((count) => count + 1)}>
                <Send className="size-4" aria-hidden /> Enviar
              </button>
            )}
          </div>
        </div>

        <div role="tabpanel" aria-label={panelLabels[active]} className="rf-split">
          {active === "webhook" && <WebhookExample body={source} onBody={set} sendSignal={sendSignal} />}
          {active === "mock" && <MockExample source={source} onSource={set} sendSignal={sendSignal} />}
          {active === "variables" && <VariablesExample source={source} onSource={set} />}
          {active === "routes" && <RoutesExample source={source} onSource={set} />}
        </div>
      </div>
    </section>
  );
}
