import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";

const base = `*/api/workspaces/${workspaceToken}`;
const execId = "0190a1b2-0000-7000-8000-0000000000a1";
const savedId = "0190a1b2-0000-7000-8000-0000000000b1";

const requestDetail = {
  method: "GET",
  url: "https://example.com/",
  headers: { Authorization: ["***"] },
  query: {},
  contentType: null,
  bodyFormat: "empty",
  body: null,
  bodyBase64: "",
  sizeBytes: 0,
  followRedirects: true,
  timeoutMs: null,
};

function execution(overrides: Record<string, unknown> = {}) {
  return {
    id: execId,
    savedRequestId: null,
    startedAt: "2026-11-23T10:00:00Z",
    durationMs: 132,
    outcome: "success",
    errorMessage: null,
    environmentName: null,
    collectionId: null,
    collectionName: null,
    template: null,
    request: requestDetail,
    response: {
      statusCode: 200,
      reasonPhrase: "OK",
      httpVersion: "1.1",
      headers: { "Content-Type": ["application/json"] },
      contentType: "application/json",
      contentEncoding: null,
      bodyFormat: "json",
      body: '{"id":1}',
      bodyBase64: "",
      sizeBytes: 8,
      truncated: false,
      finalUrl: "https://example.com/final",
    },
    redirects: [{ statusCode: 302, fromUrl: "https://example.com/", toUrl: "https://example.com/final" }],
    ...overrides,
  };
}

function setup(path = "requests", saved: unknown[] = []) {
  signIn();
  server.use(
    myWorkspaces,
    http.get(`${base}/requests`, () => HttpResponse.json({ items: saved })),
    http.get(`${base}/environments`, () => HttpResponse.json({ items: [{ id: "e1", name: "staging", variableCount: 1, updatedAt: "2026-11-23T00:00:00Z" }] })),
  );
  return renderApp(`/w/${workspaceToken}/${path}`);
}

describe("request studio", () => {
  it("sends the request with the chosen environment and renders the response", async () => {
    let sent: { body: unknown; environment: string | null } | undefined;
    server.use(
      http.post(`${base}/executions`, async ({ request }) => {
        sent = { body: await request.json(), environment: new URL(request.url).searchParams.get("environment") };
        return HttpResponse.json(execution(), { status: 201 });
      }),
    );
    const { user } = setup();

    expect(await screen.findByText("Nada salvo ainda")).toBeInTheDocument();
    expect(screen.getByText("Nenhuma resposta ainda")).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText("Método"), "POST");
    await user.type(screen.getByLabelText("URL"), "https://example.com/");
    await user.click(screen.getByRole("button", { name: "Adicionar headers" }));
    await user.type(screen.getByLabelText("Headers: nome 1"), "X-Tag");
    await user.type(screen.getByLabelText("Headers: valor 1"), "a");
    await user.type(screen.getByLabelText("Corpo"), "hello");
    await user.type(screen.getByLabelText("Timeout (ms)"), "5000");
    await user.selectOptions(await screen.findByRole("combobox", { name: "Environment" }), "staging");
    await user.click(screen.getByRole("button", { name: "Enviar" }));

    const response = await screen.findByRole("region", { name: "Resposta" });
    expect(within(response).getByText("200 OK")).toBeInTheDocument();
    expect(within(response).getByText("132 ms")).toBeInTheDocument();
    expect(within(response).getByText("application/json")).toBeInTheDocument();
    expect(within(response).getByLabelText("Corpo da resposta")).toHaveTextContent('{ "id": 1 }');
    expect(within(response).getByText(/https:\/\/example.com\/ → https:\/\/example.com\/final/)).toBeInTheDocument();
    expect(sent).toEqual({
      environment: "staging",
      body: {
        method: "POST",
        url: "https://example.com/",
        headers: { "X-Tag": ["a"] },
        query: null,
        body: "hello",
        bodyEncoding: "text",
        contentType: null,
        followRedirects: true,
        timeoutMs: 5000,
      },
    });
  });

  it("shows a blocked destination outcome", async () => {
    server.use(
      http.post(`${base}/executions`, () =>
        HttpResponse.json(execution({ outcome: "blocked_destination", errorMessage: "Destination resolves to a private address.", response: null, redirects: [] }), { status: 201 }),
      ),
    );
    const { user } = setup();
    await user.type(await screen.findByLabelText("URL"), "http://127.0.0.1");
    await user.click(screen.getByRole("button", { name: "Enviar" }));

    const response = await screen.findByRole("region", { name: "Resposta" });
    expect(within(response).getByText("Destino bloqueado")).toBeInTheDocument();
    expect(within(response).getByRole("alert")).toHaveTextContent("blocked_destination: Destination resolves to a private address.");
  });

  it("shows the API field errors on the form", async () => {
    server.use(
      http.post(`${base}/executions`, () =>
        HttpResponse.json({ status: 400, title: "One or more validation errors occurred.", errors: { Url: ["Url must be an absolute http(s) URL."] } }, { status: 400 }),
      ),
    );
    const { user } = setup();
    await user.type(await screen.findByLabelText("URL"), "not-a-url");
    await user.click(screen.getByRole("button", { name: "Enviar" }));

    expect(await screen.findAllByText("Url must be an absolute http(s) URL.")).not.toHaveLength(0);
    expect(screen.getByLabelText("URL")).toHaveAttribute("aria-invalid", "true");
  });

  it("previews the resolved request with secrets masked", async () => {
    server.use(
      http.post(`${base}/previews`, () =>
        HttpResponse.json({ environmentName: null, request: { ...requestDetail, url: "https://api.test/orders" }, usedVariables: ["baseUrl", "token"], missingVariables: ["tenant"] }),
      ),
    );
    const { user } = setup();
    await user.type(await screen.findByLabelText("URL"), "{{{{baseUrl}}/orders");
    await user.click(screen.getByRole("button", { name: "Preview" }));

    const preview = await screen.findByRole("region", { name: "Requisição resolvida" });
    expect(within(preview).getByText("https://api.test/orders")).toBeInTheDocument();
    expect(within(preview).getByText("***")).toBeInTheDocument();
    expect(screen.getByText("Variáveis usadas: baseUrl, token")).toBeInTheDocument();
    expect(screen.getByText("Variáveis não definidas: tenant")).toBeInTheDocument();
  });

  it("saves a request, lists it, opens it and updates it", async () => {
    const savedBody = { id: savedId, name: "Home", createdAt: "2026-11-23T00:00:00Z", updatedAt: "2026-11-23T00:00:00Z", method: "GET", url: "https://example.com/", headers: {}, query: { q: ["1"] }, body: null, bodyEncoding: "text", contentType: null, followRedirects: true, timeoutMs: null };
    let list: unknown[] = [];
    let updated: unknown;
    server.use(
      http.post(`${base}/requests`, async ({ request }) => {
        const body = (await request.json()) as { name: string };
        list = [{ id: savedId, name: body.name, method: "GET", url: "https://example.com/", updatedAt: "2026-11-23T00:00:00Z", collectionId: null, folderId: null }];
        return HttpResponse.json(savedBody, { status: 201 });
      }),
      http.get(`${base}/requests/${savedId}`, () => HttpResponse.json(savedBody)),
      http.put(`${base}/requests/${savedId}`, async ({ request }) => {
        updated = await request.json();
        return HttpResponse.json(savedBody);
      }),
    );
    const { user } = setup();
    server.use(http.get(`${base}/requests`, () => HttpResponse.json({ items: list })));

    await user.type(await screen.findByLabelText("URL"), "https://example.com/");
    await user.type(screen.getByLabelText("Nome"), "Home");
    await user.click(screen.getByRole("button", { name: "Salvar" }));

    const saved = await screen.findByRole("list", { name: "Requisições salvas" });
    expect(within(saved).getByText("Home")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Atualizar" })).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Nova" }));
    expect(screen.getByLabelText("URL")).toHaveValue("");
    await user.click(within(saved).getByText("Home"));
    expect(await screen.findByDisplayValue("1")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Atualizar" }));

    await screen.findByText("Salvo.");
    expect(updated).toMatchObject({ name: "Home", url: "https://example.com/", query: { q: ["1"] } });
  });

  it("runs a saved request", async () => {
    server.use(http.post(`${base}/requests/${savedId}/execute`, () => HttpResponse.json(execution({ savedRequestId: savedId }), { status: 201 })));
    const { user } = setup("requests", [{ id: savedId, name: "Home", method: "GET", url: "https://example.com/", updatedAt: "2026-11-23T00:00:00Z", collectionId: null, folderId: null }]);

    await user.click(await screen.findByRole("button", { name: "Executar Home" }));
    expect(await screen.findByText("200 OK")).toBeInTheDocument();
  });

  it("pages through the history", async () => {
    const summary = (n: number) => ({ id: `0190a1b2-0000-7000-8000-${String(n).padStart(12, "0")}`, startedAt: "2026-11-23T10:00:00Z", method: "GET", url: `https://example.com/${n}`, outcome: "success", statusCode: 200, durationMs: n, sizeBytes: 10, savedRequestId: null });
    const cursors: (string | null)[] = [];
    server.use(
      http.get(`${base}/executions`, ({ request }) => {
        const cursor = new URL(request.url).searchParams.get("Cursor");
        cursors.push(cursor);
        return cursor
          ? HttpResponse.json({ items: [summary(3)], nextCursor: null })
          : HttpResponse.json({ items: [summary(1), summary(2)], nextCursor: "c2" });
      }),
    );
    const { user } = setup("requests/history");

    expect(await screen.findByText("https://example.com/2")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Carregar mais" }));
    expect(await screen.findByText("https://example.com/3")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Carregar mais" })).not.toBeInTheDocument();
    expect(cursors).toEqual([null, "c2"]);
  });

  it("shows the empty history", async () => {
    server.use(http.get(`${base}/executions`, () => HttpResponse.json({ items: [], nextCursor: null })));
    setup("requests/history");
    expect(await screen.findByText("Nenhuma execução ainda")).toBeInTheDocument();
  });

  it("replays an execution, asking for the masked header", async () => {
    const newId = "0190a1b2-0000-7000-8000-0000000000a2";
    const bodies: unknown[] = [];
    server.use(
      http.get(`${base}/executions/${execId}`, () => HttpResponse.json(execution())),
      http.get(`${base}/executions/${newId}`, () => HttpResponse.json(execution({ id: newId, durationMs: 77 }))),
      http.post(`${base}/replays/executions`, async ({ request }) => {
        const body = (await request.json()) as { overrides: unknown };
        bodies.push(body);
        if (!body.overrides) {
          return HttpResponse.json(
            { status: 400, code: "replay.masked_value", detail: "These headers were masked in history and must be provided: Authorization.", headers: ["Authorization"] },
            { status: 400 },
          );
        }
        return HttpResponse.json({ id: "r1", executionId: newId }, { status: 201 });
      }),
    );
    const { user } = setup(`requests/history/${execId}`);

    expect(await screen.findByText("132 ms")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Repetir" }));
    await user.type(await screen.findByLabelText("Authorization"), "Bearer real");
    await user.click(screen.getByRole("button", { name: "Repetir" }));

    expect(await screen.findByText("77 ms")).toBeInTheDocument();
    expect(bodies[1]).toMatchObject({ executionId: execId, environment: null, overrides: { headers: { set: { Authorization: ["Bearer real"] } } } });
  });
});
