import { act, fireEvent, screen, within } from "@testing-library/react";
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

function openTab(name: string) {
  fireEvent.click(screen.getByRole("tab", { name }));
}

describe("landing page", () => {
  it("is public, with the playground right under the hero", () => {
    renderApp("/");

    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent("Toda requisição deixa rastro.");
    expect(screen.getByRole("tab", { name: "Webhook ao vivo" })).toHaveAttribute("aria-selected", "true");
    expect(screen.getByRole("link", { name: "Criar conta grátis" })).toHaveAttribute("href", "/register");
    for (const id of ["recursos", "interface", "casos", "garantias", "comecar"]) {
      expect(document.getElementById(id)).not.toBeNull();
    }
  });

  it("points signed-in visitors to the app", () => {
    signIn();
    renderApp("/");

    expect(screen.getAllByRole("link", { name: "Abrir o app" })[0]).toHaveAttribute("href", "/app");
  });

  it("creates a real inbox on Enviar, sends the edited body and shows it arriving", async () => {
    let sent: { path: string; body: string } | undefined;
    server.use(
      http.post("*/api/inboxes", () => HttpResponse.json({ token, url, createdAt: "2026-11-23T00:00:00Z", expiresAt: "2099-01-01T00:00:00Z" }, { status: 201 })),
      http.get(`*/api/inboxes/${token}/events`, () => HttpResponse.json({ items: [], nextCursor: null })),
      http.post(`*/in/${token}/*`, async ({ request }) => {
        sent = { path: new URL(request.url).pathname, body: await request.text() };
        return HttpResponse.json({ id: "e1" });
      }),
      http.get(`*/api/inboxes/${token}/events/e1`, () => HttpResponse.json({ id: "e1", body: '{\n  "ok": true\n}' })),
    );
    const { user } = renderApp("/");

    fireEvent.change(screen.getByLabelText("Corpo do webhook"), { target: { value: '{"ok":true}' } });
    await user.clear(screen.getByLabelText("Caminho do envio"));
    await user.type(screen.getByLabelText("Caminho do envio"), "/stripe");
    await user.click(screen.getByRole("button", { name: "Enviar" }));

    expect(await screen.findByText(url)).toBeInTheDocument();
    await vi.waitFor(() => expect(sent).toEqual({ path: `/in/${token}/stripe`, body: '{"ok":true}' }));
    expect(hub.args).toContain(token);

    act(() => hub.listeners.get("EventCaptured")?.({ id: "e1", inboxToken: token, method: "POST", path: "/stripe", receivedAt: "2026-11-23T12:00:00Z", sizeBytes: 11 }));
    const list = screen.getByRole("list", { name: "Requests recebidos" });
    expect(within(list).getByText("/stripe")).toBeInTheDocument();
    expect(await within(list).findByText(/"ok": true/)).toBeInTheDocument();
  });

  it("evaluates the mock rule with the request values after the rule's delay", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      renderApp("/");
      openTab("Mock com template");

      fireEvent.click(screen.getByRole("button", { name: "Enviar" }));
      expect(screen.getByText(/Segurando a resposta por 600 ms/)).toBeInTheDocument();
      await act(async () => {
        await vi.advanceTimersByTimeAsync(600);
      });

      const preview = screen.getByText(/X-RelayFox-Mock: matched/).closest(".rf-response") as HTMLElement;
      expect(within(preview).getByText("200")).toBeInTheDocument();
      expect(preview).toHaveTextContent('"id": "42"');
      expect(preview).toHaveTextContent('"cliente": "ana"');
      expect(preview).toHaveTextContent("Sem valor, ficou como está: {{frete}}");
    } finally {
      vi.useRealTimers();
    }
  });

  it("shows an unmatched mock as 404 and invalid JSON as an error", () => {
    renderApp("/");
    openTab("Mock com template");

    fireEvent.change(screen.getByLabelText("Caminho chamado no mock"), { target: { value: "/clientes/1" } });
    fireEvent.change(screen.getByLabelText("Regra do mock"), { target: { value: '{"method":"GET","path":"/pedidos/{id}","delayMs":0}' } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar" }));
    return vi.waitFor(() => {
      expect(screen.getByText(/X-RelayFox-Mock: unmatched/)).toBeInTheDocument();
      fireEvent.change(screen.getByLabelText("Regra do mock"), { target: { value: "{ quebrado" } });
      expect(screen.getAllByRole("alert")[0]).toHaveTextContent("JSON inválido");
    });
  });

  it("resolves variables live and masks secrets in the history view", () => {
    renderApp("/");
    openTab("Variáveis e segredos");

    const panel = screen.getByRole("tabpanel", { name: "Variáveis e segredos" });
    expect(panel).toHaveTextContent("Authorization: Bearer sk_test_8Hq2mZ0x");
    expect(panel).toHaveTextContent("Authorization: Bearer ***");
    expect(panel).toHaveTextContent("Faltam valores para loja");

    fireEvent.change(screen.getByLabelText("Variáveis do environment"), { target: { value: '{"baseUrl":"https://prod","pedidoId":"1","token":"aberto","loja":"centro"}' } });
    expect(panel).toHaveTextContent("GET https://prod/pedidos/1");
    expect(panel).not.toHaveTextContent("Faltam valores");
    expect(panel).not.toHaveTextContent("***");
  });

  it("picks the most specific route as you type", () => {
    renderApp("/");
    openTab("Qual regra responde");

    const ranking = () => screen.getByRole("list", { name: "Regras em ordem de preferência" });
    expect(within(ranking()).getByText("responde").closest("li")).toHaveTextContent("/pedidos/especial");

    fireEvent.change(screen.getByLabelText("Caminho da chamada"), { target: { value: "/pedidos/9/itens" } });
    expect(within(ranking()).getByText("responde").closest("li")).toHaveTextContent("/pedidos/*");
  });

  it("restores an edited example", () => {
    renderApp("/");
    openTab("Qual regra responde");
    const restore = screen.getByRole("button", { name: "Restaurar" });
    expect(restore).toBeDisabled();

    fireEvent.change(screen.getByLabelText("Regras do mock"), { target: { value: "[]" } });
    expect(restore).toBeEnabled();
    fireEvent.click(restore);
    expect((screen.getByLabelText("Regras do mock") as HTMLTextAreaElement).value).toContain("/pedidos/especial");
  });

  it("switches the capability shown in the manual", () => {
    renderApp("/");
    const index = screen.getByRole("list", { name: "Recursos" });

    fireEvent.click(within(index).getByRole("button", { name: /Mock Server/ }));

    expect(within(index).getByRole("button", { name: /Mock Server/ })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getAllByText(/Regras por método, caminho com parâmetros/).length).toBeGreaterThan(0);
  });

  it("shows the commands for each way to start, with copy buttons", async () => {
    const { user } = renderApp("/");
    const start = document.getElementById("comecar") as HTMLElement;

    expect(start).toHaveTextContent("docker compose up -d --build");
    await user.click(within(start).getByRole("tab", { name: "Do código" }));
    expect(start).toHaveTextContent("dotnet run --project RelayFox.API.csproj");

    const [copy] = within(start).getAllByRole("button", { name: /Copiar/ });
    await user.click(copy as HTMLElement);
    expect(await navigator.clipboard.readText()).toContain("dotnet user-secrets set");
  });
});
