import { Check, Copy } from "lucide-react";
import { useCallback, useEffect, useState } from "react";
import { api, type Schemas } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { useHubSubscription } from "@/realtime/hub";
import { cn } from "@/ui";

type DemoInbox = { token: string; url: string; expiresAt: string };
type Received = { id: string; method: string; path: string; receivedAt: string; sizeBytes: number; body?: string | undefined };
type Captured = { id: string; inboxToken: string; method: string; path: string; receivedAt: string; sizeBytes: number };

const storageKey = "relayfox.demoInbox";
const timeFormat = new Intl.DateTimeFormat("pt-BR", { timeStyle: "medium" });

function loadInbox(): DemoInbox | null {
  try {
    const stored = JSON.parse(localStorage.getItem(storageKey) ?? "null") as DemoInbox | null;
    return stored && new Date(stored.expiresAt).getTime() > Date.now() ? stored : null;
  } catch {
    return null;
  }
}

function saveInbox(inbox: DemoInbox) {
  try {
    localStorage.setItem(storageKey, JSON.stringify(inbox));
  } catch {
    // Without storage the demo still works; it just starts over on reload.
  }
}

async function bodyOf(inboxToken: string, eventId: string): Promise<string | undefined> {
  const detail = await api.GET("/api/inboxes/{token}/events/{eventId}", { params: { path: { token: inboxToken, eventId } } });
  return detail.data?.body ?? undefined;
}

/**
 * The hero of the landing page: a real, anonymous inbox. Visitors get a URL, send it anything,
 * and watch each request land here in real time. No account needed (inboxes are public by token).
 */
export function LiveInbox() {
  const [inbox, setInbox] = useState<DemoInbox | null>(loadInbox);
  const [received, setReceived] = useState<Received[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [copied, setCopied] = useState<"url" | "curl" | null>(null);

  const add = useCallback((item: Received) => {
    setReceived((current) => (current.some((existing) => existing.id === item.id) ? current : [item, ...current].slice(0, 6)));
  }, []);

  // Requests that arrived while the page was closed.
  useEffect(() => {
    if (!inbox) return;
    let cancelled = false;
    void api.GET("/api/inboxes/{token}/events", { params: { path: { token: inbox.token }, query: { Limit: 6 } } }).then((result) => {
      if (cancelled || !result.data) return;
      setReceived(result.data.items.map((item: Schemas["EventSummaryResponse"]) => ({ ...item })));
    });
    return () => {
      cancelled = true;
    };
  }, [inbox]);

  const status = useHubSubscription<Captured>({
    hub: "/hubs/inbox",
    eventName: "EventCaptured",
    subscribeArg: inbox?.token ?? null,
    onMessage: (message) => {
      if (message.inboxToken !== inbox?.token) return;
      add(message);
      void bodyOf(message.inboxToken, message.id).then((body) =>
        setReceived((current) => current.map((item) => (item.id === message.id ? { ...item, body } : item))),
      );
    },
  });

  async function create() {
    setBusy(true);
    setError(null);
    try {
      const created = unwrap(await api.POST("/api/inboxes", { body: { ttlMinutes: 60 } }));
      const next = { token: created.token, url: created.url, expiresAt: created.expiresAt };
      saveInbox(next);
      setReceived([]);
      setInbox(next);
    } catch (failure) {
      setError(messageOf(failure));
    } finally {
      setBusy(false);
    }
  }

  async function sendTest() {
    if (!inbox) return;
    setError(null);
    // Same origin as the page (the dev proxy / reverse proxy forwards /in to the API).
    const response = await fetch(`/in/${inbox.token}/pedidos`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ evento: "pedido.pago", valor: 4200, moeda: "BRL" }),
    }).catch(() => null);
    if (!response?.ok) setError("O request de teste não chegou. Tente de novo em alguns segundos.");
  }

  async function copy(kind: "url" | "curl", text: string) {
    try {
      await navigator.clipboard.writeText(text);
      setCopied(kind);
      setTimeout(() => setCopied(null), 1500);
    } catch {
      setError("Não deu para copiar. Selecione o texto e copie manualmente.");
    }
  }

  const curl = inbox ? `curl -X POST ${inbox.url}/pedidos -H "Content-Type: application/json" -d '{"ok":true}'` : "";

  return (
    <section aria-label="Inbox de teste ao vivo" className="landing-receipt relative w-full max-w-2xl rounded-xl text-left">
      <header className="flex flex-wrap items-center justify-between gap-2 border-b border-dashed border-[#3a4150] px-5 py-3">
        <p className="font-hand text-2xl text-chalk">sua inbox de teste</p>
        {inbox && (
          <span className="flex items-center gap-2 text-xs text-[#9aa4b5]" role="status">
            <span className={cn("size-2 rounded-full", status === "connected" ? "bg-signal" : "bg-[#9aa4b5]")} aria-hidden />
            {status === "connected" ? "ouvindo" : "conectando"}
          </span>
        )}
      </header>

      {!inbox ? (
        <div className="flex flex-col items-start gap-4 px-5 py-6">
          <p className="text-[15px] leading-relaxed text-[#c9c3b6]">
            Gere uma URL agora e mande qualquer coisa para ela: um <code className="font-mono text-chalk">curl</code>, o seu sistema, um provedor de pagamento. Cada
            request aparece aqui na hora. Vale por uma hora, sem conta.
          </p>
          <button type="button" onClick={() => void create()} disabled={busy} className="landing-cta">
            {busy ? "Criando…" : "Gerar minha URL"}
          </button>
        </div>
      ) : (
        <div className="flex flex-col gap-4 px-5 py-5">
          <div className="flex items-center gap-2">
            <code className="min-w-0 flex-1 truncate rounded-md bg-[#0d1016] px-3 py-2 font-mono text-[13px] text-chalk" title={inbox.url}>
              {inbox.url}
            </code>
            <button type="button" onClick={() => void copy("url", inbox.url)} className="landing-icon-button" aria-label="Copiar URL">
              {copied === "url" ? <Check className="size-4" aria-hidden /> : <Copy className="size-4" aria-hidden />}
            </button>
          </div>
          <div className="flex flex-wrap items-center gap-3 text-sm">
            <button type="button" onClick={() => void sendTest()} className="landing-cta">
              Mandar um request de teste
            </button>
            <button type="button" onClick={() => void copy("curl", curl)} className="text-wire underline-offset-4 hover:underline">
              {copied === "curl" ? "Comando copiado" : "Copiar comando curl"}
            </button>
          </div>

          <ol aria-label="Requests recebidos" aria-live="polite" className="flex flex-col gap-2">
            {received.length === 0 && (
              <li className="rounded-md border border-dashed border-[#3a4150] px-3 py-4 text-center text-sm text-[#9aa4b5]">
                Esperando o primeiro request…
              </li>
            )}
            {received.map((item) => (
              <li key={item.id} className="landing-arrival rounded-md bg-[#0d1016] px-3 py-2.5">
                <div className="flex flex-wrap items-baseline gap-x-3 font-mono text-[13px]">
                  <span className="font-semibold text-signal">{item.method}</span>
                  <span className="min-w-0 flex-1 truncate text-chalk">{item.path}</span>
                  <span className="text-[#9aa4b5]">{timeFormat.format(new Date(item.receivedAt))}</span>
                </div>
                {item.body && <pre className="mt-1.5 max-h-24 overflow-auto font-mono text-xs text-[#c9c3b6]">{item.body}</pre>}
              </li>
            ))}
          </ol>
        </div>
      )}

      {error && (
        <p role="alert" className="border-t border-dashed border-[#3a4150] px-5 py-3 text-sm text-[#f2a07b]">
          {error}
        </p>
      )}
    </section>
  );
}
