import { Eye, EyeOff } from "lucide-react";
import { useState } from "react";
import { CopyButton } from "../lib/parts";

const methods = ["GET", "POST", "PUT", "PATCH", "DELETE"] as const;
const statuses = [
  { code: 200, text: "OK" },
  { code: 201, text: "Created" },
  { code: 404, text: "Not Found" },
  { code: 499, text: "cancelada pelo cliente" },
  { code: 503, text: "Service Unavailable" },
];

function SecretRow() {
  const [secret, setSecret] = useState(true);
  return (
    <div className="rf-var-row">
      <code>token</code>
      <span className="rf-var-value">{secret ? "***" : "sk_test_8Hq2mZ0x"}</span>
      <button type="button" className="rf-button rf-button-quiet" aria-pressed={secret} onClick={() => setSecret((value) => !value)}>
        {secret ? <EyeOff className="size-4" aria-hidden /> : <Eye className="size-4" aria-hidden />}
        {secret ? "Secreta" : "Visível"}
      </button>
    </div>
  );
}

function RunProgress() {
  const [step, setStep] = useState(0);
  const items = ["Listar pedidos", "Criar pedido", "Pagar pedido", "Cancelar pedido"];
  return (
    <div className="rf-run">
      <ol>
        {items.map((item, index) => (
          <li key={item} data-state={index < step ? (index === 3 ? "fail" : "ok") : index === step ? "now" : "todo"}>
            <span>{item}</span>
            <span>{index < step ? (index === 3 ? "409" : "200") : index === step ? "rodando" : ""}</span>
          </li>
        ))}
      </ol>
      <button type="button" className="rf-button rf-button-quiet" onClick={() => setStep((value) => (value >= items.length ? 0 : value + 1))}>
        {step >= items.length ? "Rodar de novo" : "Próximo request"}
      </button>
    </div>
  );
}

/** The interface's own building blocks, working, as they look inside the app. */
export function Pieces() {
  const [method, setMethod] = useState<(typeof methods)[number]>("POST");

  return (
    <section id="interface" aria-labelledby="interface-title" className="rf-section">
      <header className="rf-section-head">
        <h2 id="interface-title">As peças que você vai usar todo dia</h2>
        <p>Estas são as partes reais da interface, funcionando. Clique nelas.</p>
      </header>

      <div className="rf-pieces">
        <figure className="rf-piece rf-piece-wide">
          <figcaption>Método e status</figcaption>
          <div className="rf-method-picker" role="radiogroup" aria-label="Método">
            {methods.map((item) => (
              <button key={item} type="button" role="radio" aria-checked={method === item} onClick={() => setMethod(item)} className="rf-method" data-method={item}>
                {item}
              </button>
            ))}
          </div>
          <ul className="rf-statuses">
            {statuses.map((status) => (
              <li key={status.code} data-tone={status.code < 300 ? "ok" : status.code < 500 ? "warn" : "bad"}>
                <strong>{status.code}</strong> {status.text}
              </li>
            ))}
          </ul>
        </figure>

        <figure className="rf-piece">
          <figcaption>Variável secreta</figcaption>
          <SecretRow />
        </figure>

        <figure className="rf-piece rf-piece-tall">
          <figcaption>Run de collection</figcaption>
          <RunProgress />
        </figure>

        <figure className="rf-piece rf-piece-wide">
          <figcaption>URL pública com cópia</figcaption>
          <div className="rf-url">
            <code>https://relayfox.dev/mock/a9F2kQ/pedidos/42</code>
            <CopyButton text="https://relayfox.dev/mock/a9F2kQ/pedidos/42" label="Copiar a URL do mock" />
          </div>
        </figure>

        <figure className="rf-piece rf-piece-wide">
          <figcaption>Cadeia na Timeline</figcaption>
          <ol className="rf-chain">
            <li><span className="rf-chain-kind">webhook</span><code>POST /stripe</code><span>chegou do provedor</span></li>
            <li><span className="rf-chain-kind">replay</span><code>localhost:3000/hooks</code><span>reenviado com X-Debug</span></li>
            <li><span className="rf-chain-kind">execução</span><code>200 em 34 ms</code><span>seu servidor respondeu</span></li>
          </ol>
        </figure>
      </div>
    </section>
  );
}
