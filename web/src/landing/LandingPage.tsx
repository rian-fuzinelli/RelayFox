import type { ReactNode } from "react";
import { Link } from "react-router";
import { useSession } from "@/auth/auth";
import { Fox } from "./Fox";
import { LiveInbox } from "./LiveInbox";

/** A page of the notebook: a handwritten page number, a title, the explanation and a preview of the real screen. */
function NotebookPage({ number, id, title, children, preview }: { number: number; id: string; title: string; children: ReactNode; preview: ReactNode }) {
  return (
    <section id={id} aria-labelledby={`${id}-title`} className="landing-page scroll-mt-24">
      <p className="font-hand text-xl text-[#9aa4b5]">página {number}</p>
      <h2 id={`${id}-title`} className="mt-1 text-3xl font-semibold tracking-tight text-chalk sm:text-4xl">
        {title}
      </h2>
      <div className="mt-4 max-w-[62ch] text-[15px] leading-relaxed text-[#c9c3b6]">{children}</div>
      <div className="mt-8">{preview}</div>
    </section>
  );
}

function Pane({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <div className={`rounded-lg border border-[#2f3644] bg-[#0d1016] p-4 font-mono text-[13px] leading-6 ${className}`}>{children}</div>;
}

const studioPreview = (
  <div className="grid gap-3 md:grid-cols-2">
    <Pane>
      <p>
        <span className="text-wire">GET</span> <span className="text-chalk">{"{{baseUrl}}"}/pedidos/42</span>
      </p>
      <p className="text-[#9aa4b5]">Authorization: Bearer ***</p>
      <p className="mt-3 font-sans text-xs text-[#9aa4b5]">environment: staging</p>
    </Pane>
    <Pane>
      <p>
        <span className="text-signal">200 OK</span> <span className="text-[#9aa4b5]">· 87 ms · 214 B</span>
      </p>
      <pre className="mt-1 text-chalk">{`{
  "id": 42,
  "status": "pago",
  "total": 4200
}`}</pre>
    </Pane>
  </div>
);

const mockPreview = (
  <div className="grid gap-3 md:grid-cols-[1fr_auto_1fr] md:items-center">
    <Pane>
      <p className="font-sans text-xs text-[#9aa4b5]">regra</p>
      <p>
        <span className="text-wire">GET</span> <span className="text-chalk">/pedidos/{"{id}"}</span>
      </p>
      <p className="text-[#9aa4b5]">atraso: 800 ms</p>
    </Pane>
    <p className="text-center font-hand text-2xl text-[#9aa4b5]" aria-hidden>
      responde
    </p>
    <Pane>
      <p>
        <span className="text-signal">200</span> <span className="text-chalk">{`{"id":"{{request.path.id}}"}`}</span>
      </p>
      <p className="text-[#9aa4b5]">/mock/a9F…/pedidos/7 → {`{"id":"7"}`}</p>
    </Pane>
  </div>
);

const chainPreview = (
  <ol className="flex flex-col gap-2" aria-label="Exemplo de cadeia na Timeline">
    {[
      ["webhook", "POST /stripe", "recebido do provedor"],
      ["replay", "→ localhost:3000/hooks", "reenviado com um header a mais"],
      ["execução", "200 OK em 34 ms", "seu servidor respondeu"],
    ].map(([kind, what, note]) => (
      <li key={kind} className="flex flex-wrap items-baseline gap-x-4 rounded-lg border border-[#2f3644] bg-[#0d1016] px-4 py-3">
        <span className="w-24 font-hand text-xl text-wire">{kind}</span>
        <span className="font-mono text-[13px] text-chalk">{what}</span>
        <span className="text-sm text-[#9aa4b5]">{note}</span>
      </li>
    ))}
  </ol>
);

const runPreview = (
  <Pane className="max-w-xl">
    {[
      ["Listar pedidos", "200", "41 ms"],
      ["Criar pedido", "201", "63 ms"],
      ["Cancelar pedido", "409", "22 ms"],
    ].map(([name, status, time]) => (
      <p key={name} className="flex justify-between gap-4">
        <span className="font-sans text-chalk">{name}</span>
        <span className={status?.startsWith("4") ? "text-[#f2a07b]" : "text-signal"}>
          {status} <span className="text-[#9aa4b5]">· {time}</span>
        </span>
      </p>
    ))}
    <p className="mt-2 border-t border-dashed border-[#2f3644] pt-2 font-sans text-xs text-[#9aa4b5]">3 requests · 2 ok · 1 falhou</p>
  </Pane>
);

export function LandingPage() {
  const session = useSession();
  const appLink = session ? "/app" : "/login";

  return (
    <div className="landing min-h-full">
      <nav aria-label="Principal" className="sticky top-0 z-10 mx-auto flex max-w-5xl items-center gap-6 px-4 pt-4">
        <div className="landing-nav flex w-full items-center gap-6 rounded-xl px-4 py-2.5">
          <Link to="/" className="flex items-center gap-2 font-semibold text-chalk">
            <Fox className="size-7" />
            RelayFox
          </Link>
          <div className="hidden gap-5 text-sm text-[#9aa4b5] md:flex">
            <a href="#studio" className="hover:text-chalk">Request Studio</a>
            <a href="#mocks" className="hover:text-chalk">Mock Server</a>
            <a href="#timeline" className="hover:text-chalk">Timeline</a>
            <a href="#collections" className="hover:text-chalk">Collections</a>
          </div>
          <Link to={appLink} className="landing-cta ml-auto">
            {session ? "Abrir o app" : "Entrar"}
          </Link>
        </div>
      </nav>

      <main>
        <section className="mx-auto flex max-w-5xl flex-col items-center px-4 pb-24 pt-16 text-center sm:pt-24">
          <h1 className="font-hand text-chalk">
            <span className="landing-glow block text-6xl leading-none sm:text-8xl">Veja suas APIs</span>
            <span className="landing-glow mt-2 block text-4xl text-[#c9c3b6] sm:text-6xl">
              conversando <span className="landing-underline">ao vivo</span>
            </span>
          </h1>
          <p className="mt-8 max-w-[56ch] text-[17px] leading-relaxed text-[#9aa4b5]">
            Capture webhooks, monte e repita requests, simule APIs que ainda não existem e acompanhe tudo numa linha do tempo. Teste abaixo, sem criar conta.
          </p>

          <div className="relative mt-12 flex w-full justify-center">
            <LiveInbox />
            <Fox className="landing-fox absolute -bottom-6 -right-2 hidden w-32 sm:block md:-right-6 lg:-right-20 lg:w-40" />
          </div>
        </section>

        <div className="mx-auto flex max-w-4xl flex-col gap-10 px-4 pb-24">
          <NotebookPage number={1} id="studio" title="Monte um request, mande, veja a resposta." preview={studioPreview}>
            Escreva o método, a URL, os headers e o corpo. Use <code className="font-mono text-chalk">{"{{variáveis}}"}</code> de um environment para trocar de staging para produção sem reescrever nada. Os segredos ficam mascarados no histórico, e endereços internos são bloqueados.
          </NotebookPage>

          <NotebookPage number={2} id="mocks" title="Uma API falsa enquanto a de verdade não fica pronta." preview={mockPreview}>
            Crie regras por método e caminho, com parâmetros, condições de header e query e um atraso para simular lentidão. A resposta pode usar dados do próprio request. Cada chamada fica registrada.
          </NotebookPage>

          <NotebookPage number={3} id="timeline" title="De onde veio, para onde foi." preview={chainPreview}>
            Reenvie um webhook capturado para o seu servidor local, com ou sem edições. A Timeline liga cada passo: o webhook original, o replay e a resposta que ele gerou, ao vivo.
          </NotebookPage>

          <NotebookPage number={4} id="collections" title="Guarde os requests e rode todos de uma vez." preview={runPreview}>
            Organize requests em pastas e rode uma collection inteira em sequência, com o environment que quiser. Status e tempo de cada um, e o que falhou fica marcado.
          </NotebookPage>

          <section className="landing-page flex flex-col items-start gap-4 sm:flex-row sm:items-center sm:justify-between">
            <div>
              <h2 className="font-hand text-4xl text-chalk">Pronto para começar?</h2>
              <p className="mt-1 text-[15px] text-[#9aa4b5]">Crie uma conta para salvar requests, montar mocks e chamar o seu time.</p>
            </div>
            <Link to={session ? "/app" : "/register"} className="landing-cta">
              {session ? "Abrir o app" : "Criar conta"}
            </Link>
          </section>
        </div>
      </main>
    </div>
  );
}
