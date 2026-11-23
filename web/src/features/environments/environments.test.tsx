import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";

const base = `*/api/workspaces/${workspaceToken}`;
const envId = "0190a1b2-0000-7000-8000-0000000000e1";

function setup(globals: unknown[] = [], environments: unknown[] = []) {
  signIn();
  server.use(
    myWorkspaces,
    http.get(`${base}/variables`, () => HttpResponse.json({ variables: globals, updatedAt: "2026-11-23T00:00:00Z" })),
    http.get(`${base}/environments`, () => HttpResponse.json({ items: environments })),
  );
  return renderApp(`/w/${workspaceToken}/environments`);
}

describe("environments", () => {
  it("keeps an untouched secret by sending null, and sends a typed one", async () => {
    let body: { variables: unknown[] } | undefined;
    server.use(
      http.put(`${base}/variables`, async ({ request }) => {
        body = (await request.json()) as { variables: unknown[] };
        return HttpResponse.json({ variables: [{ name: "token", value: "***", secret: true }, { name: "apiKey", value: "***", secret: true }], updatedAt: "2026-11-23T01:00:00Z" });
      }),
    );
    const { user } = setup([{ name: "token", value: "***", secret: true }]);

    const value = await screen.findByLabelText("Valor da variável 1");
    expect(value).toHaveValue("");
    expect(value).toHaveAttribute("placeholder", "*** (mantém o valor atual)");

    await user.click(screen.getByRole("button", { name: "Adicionar variável" }));
    await user.type(screen.getByLabelText("Nome da variável 2"), "apiKey");
    await user.type(screen.getByLabelText("Valor da variável 2"), "s3cr3t");
    await user.click(screen.getByLabelText("Variável 2 é secreta"));
    await user.click(screen.getByRole("button", { name: "Salvar globais" }));

    expect(await screen.findByText("Salvo.")).toBeInTheDocument();
    expect(body).toEqual({
      variables: [
        { name: "token", value: null, secret: true },
        { name: "apiKey", value: "s3cr3t", secret: true },
      ],
    });
  });

  it("flags duplicate names before saving", async () => {
    const { user } = setup([{ name: "baseUrl", value: "https://a", secret: false }]);
    await user.click(await screen.findByRole("button", { name: "Adicionar variável" }));
    await user.type(screen.getByLabelText("Nome da variável 2"), "BASEURL");

    expect(screen.getAllByText("Nome repetido.")).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Salvar globais" })).toBeDisabled();
  });

  it("shows the empty state, creates an environment and shows a 409 on rename", async () => {
    let environments: unknown[] = [];
    server.use(
      http.post(`${base}/environments`, async ({ request }) => {
        const { name } = (await request.json()) as { name: string };
        environments = [{ id: envId, name, variableCount: 0, updatedAt: "2026-11-23T00:00:00Z" }];
        return HttpResponse.json({ id: envId, name, variables: [], createdAt: "2026-11-23T00:00:00Z", updatedAt: "2026-11-23T00:00:00Z" }, { status: 201 });
      }),
      http.get(`${base}/environments/${envId}`, () =>
        HttpResponse.json({ id: envId, name: "staging", variables: [], createdAt: "2026-11-23T00:00:00Z", updatedAt: "2026-11-23T00:00:00Z" }),
      ),
      http.put(`${base}/environments/${envId}`, () =>
        HttpResponse.json({ status: 409, code: "environments.duplicate_name", detail: "An environment named 'prod' already exists." }, { status: 409 }),
      ),
    );
    const { user } = setup();
    server.use(http.get(`${base}/environments`, () => HttpResponse.json({ items: environments })));

    expect(await screen.findByText("Nenhum environment")).toBeInTheDocument();
    await user.type(screen.getByLabelText("Novo environment"), "staging");
    await user.click(screen.getByRole("button", { name: "Criar" }));

    const list = await screen.findByRole("list", { name: "Lista de environments" });
    expect(within(list).getByText("staging")).toBeInTheDocument();

    const name = await screen.findByLabelText("Nome do environment");
    await user.clear(name);
    await user.type(name, "prod");
    await user.click(screen.getByRole("button", { name: "Salvar environment" }));

    expect(await screen.findByText("An environment named 'prod' already exists.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nome do environment")).toHaveAttribute("aria-invalid", "true");
  });

  it("shows the API validation error when creating", async () => {
    server.use(
      http.post(`${base}/environments`, () =>
        HttpResponse.json({ status: 400, title: "One or more validation errors occurred.", errors: { Name: ["Name may only contain letters, digits, '-' and '_'."] } }, { status: 400 }),
      ),
    );
    const { user } = setup();
    await user.type(await screen.findByLabelText("Novo environment"), "bad name");
    await user.click(screen.getByRole("button", { name: "Criar" }));

    expect(await screen.findByText("Name may only contain letters, digits, '-' and '_'.")).toBeInTheDocument();
  });

  it("shows an error when the globals fail to load", async () => {
    signIn();
    server.use(
      myWorkspaces,
      http.get(`${base}/variables`, () => HttpResponse.json({ status: 500, detail: "Falhou." }, { status: 500 })),
      http.get(`${base}/environments`, () => HttpResponse.json({ items: [] })),
    );
    renderApp(`/w/${workspaceToken}/environments`);
    expect(await screen.findByText("Falhou.")).toBeInTheDocument();
  });
});
