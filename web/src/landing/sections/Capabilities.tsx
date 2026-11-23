import { useState } from "react";
import type { Language } from "../lib/highlight";
import { CodeBlock } from "../lib/parts";

type Capability = { id: string; name: string; summary: string; detail: string; code: string; language: Language; file: string };

const capabilities: Capability[] = [
  {
    id: "inbox",
    name: "Webhook Inbox",
    summary: "Uma URL que recebe qualquer request e guarda tudo.",
    detail: "Qualquer método, caminho, header ou corpo. Você vê IP, horário, tamanho e o corpo formatado, e a lista se atualiza sozinha enquanto os requests chegam.",
    file: "terminal",
    language: "shell",
    code: `curl -X POST https://relayfox.dev/in/{{token}}/stripe \\
  -H "Stripe-Signature: t=1,v1=abc" \\
  -d '{"type":"charge.paid"}'`,
  },
  {
    id: "studio",
    name: "Request Studio",
    summary: "Monte, envie e guarde requests HTTP.",
    detail: "Método, URL, query, headers e corpo em texto ou base64. A resposta vem com status, tempo, headers e corpo formatado. Endereços internos da rede são bloqueados antes de qualquer conexão.",
    file: "pedido.http",
    language: "http",
    code: `POST {{baseUrl}}/pedidos
Authorization: Bearer {{token}}
Content-Type: application/json`,
  },
  {
    id: "environments",
    name: "Environments",
    summary: "Troque de staging para produção sem reescrever nada.",
    detail: "Variáveis globais, por collection e por environment, nessa ordem de prioridade. As secretas são criptografadas e aparecem como *** no histórico.",
    file: "producao.env.json",
    language: "json",
    code: `{
  "baseUrl": "https://api.loja.com",
  "token": { "value": "…", "secret": true }
}`,
  },
  {
    id: "mocks",
    name: "Mock Server",
    summary: "Uma API falsa para o que ainda não existe.",
    detail: "Regras por método, caminho com parâmetros e curinga, condições de header e query, atraso e prioridade. A resposta usa dados do próprio request.",
    file: "regra.json",
    language: "json",
    code: `{
  "method": "GET",
  "path": "/frete/{cep}",
  "delayMs": 1200,
  "body": { "cep": "{{request.path.cep}}", "prazo": 3 }
}`,
  },
  {
    id: "replay",
    name: "Replay",
    summary: "Reenvie o que já aconteceu, com ou sem edições.",
    detail: "Pegue um webhook capturado e mande para o seu servidor local, ou repita uma execução com outro environment. Os headers de transporte ficam de fora; o resto chega igual.",
    file: "replay.json",
    language: "json",
    code: `{
  "eventId": "01a2…",
  "targetUrl": "http://localhost:3000/hooks",
  "overrides": { "headers": { "set": { "X-Debug": ["1"] } } }
}`,
  },
  {
    id: "collections",
    name: "Collections",
    summary: "Requests em pastas, rodados em sequência.",
    detail: "Organize os requests salvos numa árvore e rode a collection inteira, ou uma pasta, com o environment que quiser. Pare na primeira falha se preferir.",
    file: "run.json",
    language: "json",
    code: `{ "folderId": null, "environment": "staging", "stopOnFailure": true }`,
  },
  {
    id: "timeline",
    name: "Timeline",
    summary: "Tudo o que aconteceu no workspace, em ordem e ao vivo.",
    detail: "Webhooks, execuções, chamadas ao mock, replays e runs numa linha só, com filtros. A cadeia liga cada coisa à que a originou.",
    file: "terminal",
    language: "shell",
    code: `curl "https://relayfox.dev/api/workspaces/{{ws}}/timeline?kinds=webhook,replay&result=failure" \\
  -H "X-Api-Key: rfx_…"`,
  },
  {
    id: "team",
    name: "Time e chaves de API",
    summary: "Convide pessoas e use a API em scripts.",
    detail: "Cada workspace tem um dono e membros convidados. Chaves de API dão acesso de membro para scripts e CI, podem ser revogadas e só aparecem inteiras uma vez.",
    file: "ci.sh",
    language: "shell",
    code: `curl -X POST https://relayfox.dev/api/workspaces/{{ws}}/collections/{{id}}/runs \\
  -H "X-Api-Key: $RELAYFOX_KEY" -d '{"stopOnFailure":true}'`,
  },
];

function Detail({ capability }: { capability: Capability }) {
  return (
    <>
      <p>{capability.detail}</p>
      <CodeBlock code={capability.code} language={capability.language} title={capability.file} />
    </>
  );
}

/** A reference-manual index: pick a capability on the left, read it on the right. */
export function Capabilities() {
  const [selected, setSelected] = useState(capabilities[0]?.id ?? "");
  const current = capabilities.find((item) => item.id === selected) ?? capabilities[0];
  if (!current) return null;

  return (
    <section id="recursos" aria-labelledby="recursos-title" className="rf-section">
      <header className="rf-section-head">
        <h2 id="recursos-title">Oito ferramentas, um caminho só</h2>
        <p>Cada parte do RelayFox cuida de um trecho da viagem de um request. Escolha uma para ver como se usa.</p>
      </header>

      <div className="rf-manual">
        <ul className="rf-manual-index" aria-label="Recursos">
          {capabilities.map((item) => (
            <li key={item.id}>
              <button
                type="button"
                aria-pressed={item.id === current.id}
                onClick={() => setSelected(item.id)}
                className="rf-manual-entry"
              >
                <span className="rf-manual-name">{item.name}</span>
                <span className="rf-manual-summary">{item.summary}</span>
              </button>
              {item.id === current.id && (
                <div className="rf-manual-inline">
                  <Detail capability={item} />
                </div>
              )}
            </li>
          ))}
        </ul>
        <article className="rf-manual-page" aria-live="polite">
          <h3>{current.name}</h3>
          <Detail capability={current} />
        </article>
      </div>
    </section>
  );
}
