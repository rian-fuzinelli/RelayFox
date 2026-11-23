import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";

const base = `*/api/workspaces/${workspaceToken}`;
const collectionId = "0190a1b2-0000-7000-8000-0000000000c1";
const folderId = "0190a1b2-0000-7000-8000-0000000000f1";
const req1 = "0190a1b2-0000-7000-8000-0000000000a1";
const req2 = "0190a1b2-0000-7000-8000-0000000000a2";

const tree = {
  id: collectionId,
  name: "Pagamentos",
  children: [
    {
      type: "folder", id: folderId, name: "Cobranças", position: 0, method: null, url: null,
      children: [{ type: "request", id: req1, name: "Criar cobrança", method: "POST", url: "{{baseUrl}}/charges", position: 0, children: null }],
    },
    { type: "request", id: req2, name: "Health", method: "GET", url: "{{baseUrl}}/health", position: 1, children: null },
  ],
};

function commonHandlers() {
  server.use(
    myWorkspaces,
    http.get(`${base}/collections/${collectionId}/tree`, () => HttpResponse.json(tree)),
    http.get(`${base}/requests`, () => HttpResponse.json({ items: [] })),
    http.get(`${base}/environments`, () => HttpResponse.json({ items: [{ id: "e1", name: "staging", variableCount: 1, updatedAt: "2026-11-23T00:00:00Z" }] })),
    http.get(`${base}/collections/${collectionId}/runs`, () => HttpResponse.json({ items: [], nextCursor: null })),
  );
}

describe("collections", () => {
  beforeEach(() => signIn());

  it("lists collections and shows the empty state", async () => {
    server.use(myWorkspaces, http.get(`${base}/collections`, () => HttpResponse.json({ items: [] })));
    renderApp(`/w/${workspaceToken}/collections`);
    expect(await screen.findByText("Nenhuma collection ainda")).toBeInTheDocument();
  });

  it("shows a name conflict when creating a collection", async () => {
    server.use(
      myWorkspaces,
      http.get(`${base}/collections`, () => HttpResponse.json({ items: [] })),
      http.post(`${base}/collections`, () =>
        HttpResponse.json({ status: 409, code: "collections.name_conflict", detail: "A collection named 'Pagamentos' already exists." }, { status: 409 }),
      ),
    );
    const { user } = renderApp(`/w/${workspaceToken}/collections`);
    await user.type(await screen.findByLabelText("Nome da nova collection"), "Pagamentos");
    await user.click(screen.getByRole("button", { name: "Criar collection" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("already exists");
  });

  it("renders the tree with folders and requests", async () => {
    commonHandlers();
    renderApp(`/w/${workspaceToken}/collections/${collectionId}`);
    const treeEl = await screen.findByRole("tree", { name: "Árvore de Pagamentos" });
    const folder = within(treeEl).getByRole("treeitem", { name: "Pasta Cobranças" });
    expect(within(folder).getByRole("treeitem", { name: "Request Criar cobrança" })).toBeInTheDocument();
    expect(within(treeEl).getByRole("treeitem", { name: "Request Health" })).toBeInTheDocument();
    expect(within(treeEl).getByText("POST")).toBeInTheDocument();
  });

  it("moves a request up with the keyboard control and into a folder with the picker", async () => {
    commonHandlers();
    const placements: unknown[] = [];
    server.use(
      http.put(`${base}/requests/${req2}/placement`, async ({ request }) => {
        placements.push(await request.json());
        return HttpResponse.json({ collectionId, folderId: null, position: 0 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/collections/${collectionId}`);
    await user.click(await screen.findByRole("button", { name: "Subir Health" }));
    await waitFor(() => expect(placements).toHaveLength(1));
    expect(placements[0]).toEqual({ collectionId, folderId: null, position: 0 });

    await user.selectOptions(screen.getByLabelText("Mover Health para"), "Cobranças");
    await waitFor(() => expect(placements).toHaveLength(2));
    expect(placements[1]).toEqual({ collectionId, folderId, position: null });
  });

  it("removes a request from the collection and surfaces a folder cycle error", async () => {
    commonHandlers();
    let removed = false;
    server.use(
      http.delete(`${base}/requests/${req1}/placement`, () => {
        removed = true;
        return new HttpResponse(null, { status: 204 });
      }),
      http.post(`${base}/collections/${collectionId}/folders/${folderId}/move`, () =>
        HttpResponse.json({ status: 409, code: "collections.folder_cycle", detail: "A folder cannot move inside itself." }, { status: 409 }),
      ),
    );
    const { user } = renderApp(`/w/${workspaceToken}/collections/${collectionId}`);
    await user.click(await screen.findByRole("button", { name: "Remover Criar cobrança da collection" }));
    await waitFor(() => expect(removed).toBe(true));

    await user.click(screen.getByRole("button", { name: "Descer Cobranças" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("cannot move inside itself");
  });

  it("runs the collection and shows each item and the totals", async () => {
    commonHandlers();
    let body: unknown;
    server.use(
      http.post(`${base}/collections/${collectionId}/runs`, async ({ request }) => {
        body = await request.json();
        return HttpResponse.json(
          {
            id: "r1", collectionId, folderId: null, environment: "staging", stopOnFailure: true, status: "stopped",
            total: 3, succeeded: 1, failed: 1, skipped: 1, startedAt: "2026-11-23T10:00:00Z", completedAt: "2026-11-23T10:00:01Z",
            items: [
              { order: 0, savedRequestId: req1, name: "Criar cobrança", executionId: "x1", method: "POST", url: "https://api/charges", statusCode: 201, durationMs: 12, result: "success", error: null },
              { order: 1, savedRequestId: req2, name: "Health", executionId: "x2", method: "GET", url: "https://api/health", statusCode: 500, durationMs: 7, result: "failed", error: null },
              { order: 2, savedRequestId: "z", name: "Outro", executionId: null, method: null, url: null, statusCode: null, durationMs: 0, result: "skipped", error: null },
            ],
          },
          { status: 201 },
        );
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/collections/${collectionId}`);
    await user.click(await screen.findByRole("tab", { name: "Runner" }));
    await user.selectOptions(await screen.findByLabelText("Environment"), "staging");
    await user.click(screen.getByLabelText("Parar na primeira falha"));
    await user.click(screen.getByRole("button", { name: "Rodar" }));

    const result = await screen.findByLabelText("Resultado da execução");
    expect(body).toEqual({ folderId: null, environment: "staging", stopOnFailure: true });
    expect(within(result).getByText("Execução interrompida")).toBeInTheDocument();
    expect(within(result).getByText("falhou")).toBeInTheDocument();
    expect(within(result).getByText("pulado")).toBeInTheDocument();
    expect(within(result).getByText("500")).toBeInTheDocument();
    const totals = within(result).getByLabelText("Totais");
    expect(totals).toHaveTextContent("Total 3");
    expect(totals).toHaveTextContent("Falhas 1");
  });

  it("keeps a secret variable when its value is left empty", async () => {
    commonHandlers();
    let body: unknown;
    server.use(
      http.get(`${base}/collections/${collectionId}/variables`, () =>
        HttpResponse.json({ variables: [{ name: "apiKey", value: "***", secret: true }, { name: "baseUrl", value: "https://x", secret: false }], updatedAt: "2026-11-23T00:00:00Z" }),
      ),
      http.put(`${base}/collections/${collectionId}/variables`, async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ variables: [], updatedAt: "2026-11-23T00:01:00Z" });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/collections/${collectionId}`);
    await user.click(await screen.findByRole("tab", { name: "Variáveis" }));
    const secret = await screen.findByLabelText("Valor da variável 1");
    expect(secret).toHaveAttribute("type", "password");
    expect(secret).toHaveValue("");
    await user.click(screen.getByRole("button", { name: "Salvar variáveis" }));
    await waitFor(() =>
      expect(body).toEqual({ variables: [{ name: "apiKey", value: null, secret: true }, { name: "baseUrl", value: "https://x", secret: false }] }),
    );
  });
});
