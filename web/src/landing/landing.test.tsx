import { act, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, server, signIn } from "@/test/server";

const hub = vi.hoisted(() => ({ listeners: new Map<string, (message: unknown) => void>(), args: [] as (string | null)[] }));
vi.mock("@/realtime/hub", () => ({
  useHubSubscription: (options: { eventName: string; subscribeArg: string | null; onMessage: (m: unknown) => void }) => {
    hub.listeners.set(options.eventName, options.onMessage);
    hub.args.push(options.subscribeArg);
    return "connected";
  },
}));

const token = "demo_tokenCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC";
const url = `https://hooks.relayfox.test/in/${token}`;

beforeEach(() => {
  hub.listeners.clear();
  hub.args = [];
});

describe("landing page", () => {
  it("is public and shows the product without signing in", async () => {
    renderApp("/");

    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent("Veja suas APIs");
    expect(screen.getByRole("button", { name: "Gerar minha URL" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Entrar" })).toHaveAttribute("href", "/login");
    expect(screen.getAllByRole("heading", { level: 2 }).length).toBeGreaterThanOrEqual(4);
  });

  it("points signed-in visitors to the app", () => {
    signIn();
    renderApp("/");

    expect(screen.getAllByRole("link", { name: "Abrir o app" })[0]).toHaveAttribute("href", "/app");
  });

  it("creates a live demo inbox, sends a test request and shows it as it arrives", async () => {
    let created: unknown;
    let sent: { path: string; body: unknown } | undefined;
    server.use(
      http.post("*/api/inboxes", async ({ request }) => {
        created = await request.json();
        return HttpResponse.json({ token, url, createdAt: "2026-11-23T00:00:00Z", expiresAt: "2099-01-01T00:00:00Z" }, { status: 201 });
      }),
      http.get(`*/api/inboxes/${token}/events`, () => HttpResponse.json({ items: [], nextCursor: null })),
      http.post(`*/in/${token}/pedidos`, async ({ request }) => {
        sent = { path: new URL(request.url).pathname, body: await request.json() };
        return HttpResponse.json({ id: "e1" });
      }),
      http.get(`*/api/inboxes/${token}/events/e1`, () => HttpResponse.json({ id: "e1", body: '{\n  "evento": "pedido.pago"\n}' })),
    );
    const { user } = renderApp("/");

    await user.click(screen.getByRole("button", { name: "Gerar minha URL" }));

    expect(await screen.findByText(url)).toBeInTheDocument();
    expect(created).toEqual({ ttlMinutes: 60 });
    expect(hub.args).toContain(token);
    expect(screen.getByText("Esperando o primeiro request…")).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Mandar um request de teste" }));
    expect(sent?.path).toBe(`/in/${token}/pedidos`);
    expect(sent?.body).toEqual({ evento: "pedido.pago", valor: 4200, moeda: "BRL" });

    act(() =>
      hub.listeners.get("EventCaptured")?.({ id: "e1", inboxToken: token, method: "POST", path: "/pedidos", receivedAt: "2026-11-23T12:00:00Z", sizeBytes: 48 }),
    );
    const list = screen.getByRole("list", { name: "Requests recebidos" });
    expect(within(list).getByText("/pedidos")).toBeInTheDocument();
    expect(await within(list).findByText(/pedido\.pago/)).toBeInTheDocument();
  });

  it("keeps the demo inbox after a reload", async () => {
    localStorage.setItem("relayfox.demoInbox", JSON.stringify({ token, url, expiresAt: "2099-01-01T00:00:00Z" }));
    server.use(
      http.get(`*/api/inboxes/${token}/events`, () =>
        HttpResponse.json({
          items: [{ id: "old", receivedAt: "2026-11-23T11:00:00Z", method: "PUT", path: "/antes", contentType: null, sizeBytes: 2, sourceIp: null }],
          nextCursor: null,
        }),
      ),
    );
    renderApp("/");

    expect(screen.getByText(url)).toBeInTheDocument();
    expect(await screen.findByText("/antes")).toBeInTheDocument();
  });
});
