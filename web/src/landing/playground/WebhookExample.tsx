import { Inbox, LoaderCircle } from "lucide-react";
import { useCallback, useEffect, useState } from "react";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { useHubSubscription } from "@/realtime/hub";
import { apiUrl } from "@/api/base";
import { CodeEditor, CopyButton } from "../lib/parts";

type DemoInbox = { token: string; url: string; expiresAt: string };
type Received = { id: string; method: string; path: string; receivedAt: string; sizeBytes: number; body?: string | undefined };
type Captured = Received & { inboxToken: string };

export const webhookDefault = `{
  "evento": "pedido.pago",
  "pedido": 4821,
  "valor": 129.9,
  "moeda": "BRL"
}`;

const storageKey = "relayfox.demoInbox";
const time = new Intl.DateTimeFormat("pt-BR", { timeStyle: "medium" });

function storedInbox(): DemoInbox | null {
  try {
    const stored = JSON.parse(localStorage.getItem(storageKey) ?? "null") as DemoInbox | null;
    return stored && new Date(stored.expiresAt).getTime() > Date.now() ? stored : null;
  } catch {
    return null;
  }
}

/** The real thing: an anonymous inbox on the API, receiving requests live. */
export function WebhookExample({ body, onBody, sendSignal }: { body: string; onBody: (value: string) => void; sendSignal: number }) {
  const [inbox, setInbox] = useState<DemoInbox | null>(storedInbox);
  const [path, setPath] = useState("/pedidos");
  const [received, setReceived] = useState<Received[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!inbox) return;
    let cancelled = false;
    void api.GET("/api/inboxes/{token}/events", { params: { path: { token: inbox.token }, query: { Limit: 5 } } }).then((result) => {
      if (cancelled || !result.data) return;
      const items = result.data.items;
      setReceived(items);
      // The list has no bodies; fetch them (at most five) so earlier requests read the same as live ones.
      for (const item of items) void withBody(inbox.token, item.id);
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
      setReceived((current) => (current.some((item) => item.id === message.id) ? current : [message, ...current].slice(0, 5)));
      void withBody(message.inboxToken, message.id);
    },
  });

  async function withBody(token: string, eventId: string) {
    const detail = await api.GET("/api/inboxes/{token}/events/{eventId}", { params: { path: { token, eventId } } });
    const body = detail.data?.body ?? undefined;
    if (body) setReceived((current) => current.map((item) => (item.id === eventId ? { ...item, body } : item)));
  }

  const create = useCallback(async () => {
    setBusy(true);
    setError(null);
    try {
      const created = unwrap(await api.POST("/api/inboxes", { body: { ttlMinutes: 60 } }));
      const next = { token: created.token, url: created.url, expiresAt: created.expiresAt };
      try {
        localStorage.setItem(storageKey, JSON.stringify(next));
      } catch {
        // Without storage the demo still works for this visit.
      }
      setReceived([]);
      setInbox(next);
      return next;
    } catch (failure) {
      setError(`Não deu para criar a URL: ${messageOf(failure)}`);
      return null;
    } finally {
      setBusy(false);
    }
  }, []);

  const send = useCallback(async () => {
    const target = inbox ?? (await create());
    if (!target) return;
    setError(null);
    const cleanPath = `/${path.replace(/^\/+/, "")}`;
    // Same origin by default (dev proxy or reverse proxy); VITE_API_URL points it at a separate API.
    const response = await fetch(apiUrl(`/in/${target.token}${cleanPath}`), {
      method: "POST",
      headers: { "Content-Type": "application/json", "X-Enviado-Por": "playground" },
      body,
    }).catch(() => null);
    if (!response?.ok) setError("O envio não chegou à API. Confira se ela está rodando e tente de novo.");
  }, [body, create, inbox, path]);

  useEffect(() => {
    if (sendSignal > 0) void send();
    // Only the toolbar button triggers a send.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sendSignal]);

  return (
    <>
      <div className="rf-pane">
        <div className="rf-pane-bar">
          <span className="rf-file">pedido-pago.json</span>
          <label className="rf-inline-field">
            <span>POST</span>
            <input aria-label="Caminho do envio" value={path} onChange={(event) => setPath(event.target.value)} spellCheck={false} />
          </label>
        </div>
        <CodeEditor value={body} onChange={onBody} language="json" label="Corpo do webhook" />
      </div>

      <div className="rf-pane rf-preview" aria-live="polite">
        <div className="rf-pane-bar">
          <span className="rf-file">sua inbox</span>
          {inbox && (
            <span className="rf-status">
              <span className={status === "connected" ? "rf-dot rf-dot-on" : "rf-dot"} aria-hidden />
              {status === "connected" ? "ouvindo" : "conectando"}
            </span>
          )}
        </div>
        <div className="rf-preview-body">
          {!inbox ? (
            <div className="rf-empty">
              <Inbox className="rf-empty-icon" aria-hidden />
              <p>Uma URL de verdade, só sua, por uma hora. Tudo o que chegar nela aparece aqui, na hora.</p>
              <button type="button" className="rf-button rf-button-primary" onClick={() => void create()} disabled={busy} aria-busy={busy}>
                {busy && <LoaderCircle className="size-4 rf-spin" aria-hidden />}
                {busy ? "Criando a URL…" : "Criar minha URL"}
              </button>
            </div>
          ) : (
            <>
              <div className="rf-url">
                <code title={inbox.url}>{inbox.url}</code>
                <CopyButton text={inbox.url} label="Copiar a URL da inbox" />
              </div>
              <p className="rf-hint">
                Mande daqui com <strong>Enviar</strong>, ou de qualquer lugar: <code>curl -X POST {inbox.url}/teste -d &apos;{"{}"}&apos;</code>
              </p>
              <ol className="rf-received" aria-label="Requests recebidos">
                {received.length === 0 && <li className="rf-waiting">Esperando o primeiro request…</li>}
                {received.map((item) => (
                  <li key={item.id} className="rf-letter">
                    <div className="rf-letter-head">
                      <span className="tok-method">{item.method}</span>
                      <span className="rf-letter-path">{item.path}</span>
                      <time dateTime={item.receivedAt}>{time.format(new Date(item.receivedAt))}</time>
                    </div>
                    {item.body && <pre>{item.body}</pre>}
                  </li>
                ))}
              </ol>
            </>
          )}
          {error && <p role="alert" className="rf-error">{error}</p>}
        </div>
      </div>
    </>
  );
}
