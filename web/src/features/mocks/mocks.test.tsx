import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";

const base = `*/api/workspaces/${workspaceToken}`;
const mockId = "0190a1b2-0000-7000-8000-0000000000m1";
const mock = {
  id: mockId, name: "Pedidos", token: "mk_abc", url: "http://localhost:18080/mock/mk_abc", environment: null,
  createdAt: "2026-11-23T00:00:00Z", updatedAt: "2026-11-23T00:00:00Z",
};

function call(n: number) {
  return {
    id: `call-${n}`, receivedAt: "2026-11-23T10:00:00Z", method: "GET", path: `/orders/${n}`, outcome: "matched",
    ruleId: "rule-1", ruleName: "Pedido por id", status: 200, durationMs: 3,
  };
}

describe("mock server", () => {
  beforeEach(() => {
    signIn();
    server.use(
      myWorkspaces,
      http.get(`${base}/mocks/${mockId}`, () => HttpResponse.json(mock)),
      http.get(`${base}/environments`, () => HttpResponse.json({ items: [] })),
    );
  });

  it("lists mock servers with their public URL", async () => {
    server.use(http.get(`${base}/mocks`, () => HttpResponse.json({ items: [{ id: mockId, name: "Pedidos", url: mock.url, ruleCount: 2, environment: "staging", updatedAt: mock.updatedAt }] })));
    renderApp(`/w/${workspaceToken}/mocks`);
    expect(await screen.findByRole("link", { name: "Pedidos" })).toBeInTheDocument();
    expect(screen.getByText(mock.url)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Copiar URL de Pedidos" })).toBeInTheDocument();
  });

  it("shows the pattern validation error on the path field, then creates the rule", async () => {
    const bodies: unknown[] = [];
    let rules: Record<string, unknown>[] = [];
    server.use(
      http.get(`${base}/mocks/${mockId}/rules`, () => HttpResponse.json({ items: rules })),
      http.post(`${base}/mocks/${mockId}/rules`, async ({ request }) => {
        const body = (await request.json()) as { path: string };
        bodies.push(body);
        if (body.path.includes("{id")) {
          if (!body.path.includes("{id}")) {
            return HttpResponse.json(
              { status: 400, code: "mocks.invalid_pattern", detail: "The path pattern '/orders/{id' is invalid: unclosed brace" },
              { status: 400 },
            );
          }
        }
        rules = [{ ...body, id: "rule-1", enabled: true, conditions: { headers: {}, query: {} }, delayMs: 0, priority: 0, createdAt: "x", updatedAt: "x" }];
        return HttpResponse.json(rules[0] ?? {}, { status: 201 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/mocks/${mockId}`);
    expect(await screen.findByTestId("mock-url")).toHaveTextContent(mock.url);
    expect(await screen.findByText("Nenhuma regra")).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Nova regra" }));
    const form = screen.getByRole("form", { name: "Nova regra" });
    await user.type(within(form).getByLabelText("Nome"), "Pedido por id");
    const path = within(form).getByLabelText("Caminho (ex.: /orders/{id})");
    await user.clear(path);
    await user.type(path, "/orders/{{id");
    await user.type(within(form).getByLabelText("Headers da resposta (Nome: valor, um por linha)"), "X-Trace: abc");
    await user.click(within(form).getByRole("button", { name: "Criar regra" }));

    expect(await within(form).findByText(/unclosed brace/)).toBeInTheDocument();
    expect(path).toHaveAttribute("aria-invalid", "true");
    expect(bodies[0]).toMatchObject({ method: "GET", path: "/orders/{id", response: { status: "200", headers: { "X-Trace": ["abc"] }, bodyEncoding: "text" } });

    await user.type(path, "}");
    await user.click(within(form).getByRole("button", { name: "Criar regra" }));
    await waitFor(() => expect(screen.queryByRole("form", { name: "Nova regra" })).not.toBeInTheDocument());
    expect(await screen.findByText("/orders/{id}")).toBeInTheDocument();
  });

  it("shows a forbidden response header error", async () => {
    server.use(
      http.get(`${base}/mocks/${mockId}/rules`, () => HttpResponse.json({ items: [] })),
      http.post(`${base}/mocks/${mockId}/rules`, () =>
        HttpResponse.json({ status: 400, code: "mocks.forbidden_response_header", detail: "The response header 'Transfer-Encoding' cannot be configured." }, { status: 400 }),
      ),
    );
    const { user } = renderApp(`/w/${workspaceToken}/mocks/${mockId}`);
    await user.click(await screen.findByRole("button", { name: "Nova regra" }));
    const form = screen.getByRole("form", { name: "Nova regra" });
    await user.type(within(form).getByLabelText("Nome"), "x");
    await user.type(within(form).getByLabelText("Headers da resposta (Nome: valor, um por linha)"), "Transfer-Encoding: chunked");
    await user.click(within(form).getByRole("button", { name: "Criar regra" }));
    expect(await within(form).findByText(/Transfer-Encoding' cannot be configured/)).toBeInTheDocument();
  });

  it("pages through calls with the cursor and opens a call", async () => {
    const cursors: (string | null)[] = [];
    server.use(
      http.get(`${base}/mocks/${mockId}/rules`, () => HttpResponse.json({ items: [] })),
      http.get(`${base}/mocks/${mockId}/calls`, ({ request }) => {
        const cursor = new URL(request.url).searchParams.get("Cursor");
        cursors.push(cursor);
        return cursor === "page-2"
          ? HttpResponse.json({ items: [call(3)], nextCursor: null })
          : HttpResponse.json({ items: [call(1), call(2)], nextCursor: "page-2" });
      }),
      http.get(`${base}/mocks/${mockId}/calls/call-3`, () =>
        HttpResponse.json({
          ...call(3), delayMs: 0, notes: "Template sem valor", missingVariables: ["request.header.X-Missing"],
          request: { queryString: "?a=1", query: { a: ["1"] }, headers: { Accept: ["*/*"] }, contentType: null, sizeBytes: 0, bodyFormat: "empty", body: null, bodyBase64: "", sourceIp: "127.0.0.1" },
          response: { status: 200, headers: { "Content-Type": ["application/json"] }, contentType: "application/json", bodyFormat: "json", body: '{"id":"3"}', bodyBase64: "" },
        }),
      ),
    );
    const { user } = renderApp(`/w/${workspaceToken}/mocks/${mockId}`);
    await user.click(await screen.findByRole("tab", { name: "Chamadas" }));
    expect(await screen.findByRole("link", { name: "/orders/1" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "/orders/3" })).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Carregar mais" }));
    expect(await screen.findByRole("link", { name: "/orders/3" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "/orders/1" })).toBeInTheDocument();
    expect(cursors).toEqual([null, "page-2"]);
    expect(screen.queryByRole("button", { name: "Carregar mais" })).not.toBeInTheDocument();

    await user.click(screen.getByRole("link", { name: "/orders/3" }));
    expect(await screen.findByRole("heading", { name: "Detalhe da chamada" })).toBeInTheDocument();
    expect(await screen.findByText("request.header.X-Missing")).toBeInTheDocument();
    expect(screen.getByText("Notas: Template sem valor")).toBeInTheDocument();
    expect(screen.getByText('{"id":"3"}')).toBeInTheDocument();
  });
});
