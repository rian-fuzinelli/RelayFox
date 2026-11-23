import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, server, signIn, testUser, workspaceToken } from "@/test/server";

const otherId = "0190a1b2-0000-7000-8000-000000000002";

function workspacesAs(role: "owner" | "member") {
  return http.get("*/api/workspaces", () =>
    HttpResponse.json({ items: [{ token: workspaceToken, role, createdAt: "2026-11-01T00:00:00Z", joinedAt: "2026-11-01T00:00:00Z" }] }),
  );
}

function membersWith(meRole: "owner" | "member") {
  const owner = meRole === "owner" ? { userId: testUser.id, email: testUser.email } : { userId: otherId, email: "boss@relayfox.test" };
  const member = meRole === "owner" ? { userId: otherId, email: "ana@relayfox.test" } : { userId: testUser.id, email: testUser.email };
  return http.get(`*/api/workspaces/${workspaceToken}/members`, () =>
    HttpResponse.json({
      items: [
        { ...owner, role: "owner", joinedAt: "2026-11-01T00:00:00Z" },
        { ...member, role: "member", joinedAt: "2026-11-02T00:00:00Z" },
      ],
    }),
  );
}

beforeEach(() => signIn());

describe("settings as owner", () => {
  it("invites and removes members", async () => {
    let invited: unknown;
    let removed: string | undefined;
    server.use(
      workspacesAs("owner"),
      membersWith("owner"),
      http.get(`*/api/workspaces/${workspaceToken}/api-keys`, () => HttpResponse.json({ items: [] })),
      http.post(`*/api/workspaces/${workspaceToken}/members`, async ({ request }) => {
        invited = await request.json();
        return HttpResponse.json({ userId: "u3", email: "novo@relayfox.test", role: "member", joinedAt: "2026-11-23T00:00:00Z" }, { status: 201 });
      }),
      http.delete(`*/api/workspaces/${workspaceToken}/members/:userId`, ({ params }) => {
        removed = params.userId as string;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/settings`);

    const members = await screen.findByRole("list", { name: "Membros" });
    expect(within(members).getByText("(você)")).toBeInTheDocument();
    expect(within(members).queryByRole("button", { name: "Sair do workspace" })).not.toBeInTheDocument();

    await user.type(screen.getByLabelText("E-mail de um usuário do RelayFox"), "novo@relayfox.test");
    await user.click(screen.getByRole("button", { name: "Convidar" }));
    await waitFor(() => expect(invited).toEqual({ email: "novo@relayfox.test" }));

    await user.click(within(members).getByRole("button", { name: "Remover ana@relayfox.test" }));
    await waitFor(() => expect(removed).toBe(otherId));
  });

  it("shows a new API key only once, with a warning and copy button", async () => {
    let keys: { id: string; name: string; prefix: string; createdAt: string; lastUsedAt: string | null; revokedAt: string | null }[] = [];
    server.use(
      workspacesAs("owner"),
      membersWith("owner"),
      http.get(`*/api/workspaces/${workspaceToken}/api-keys`, () => HttpResponse.json({ items: keys })),
      http.post(`*/api/workspaces/${workspaceToken}/api-keys`, () => {
        keys = [{ id: "k1", name: "CI", prefix: "rfk_abcd", createdAt: "2026-11-23T00:00:00Z", lastUsedAt: null, revokedAt: null }];
        return HttpResponse.json({ id: "k1", name: "CI", prefix: "rfk_abcd", key: "rfk_abcd_SECRET", createdAt: "2026-11-23T00:00:00Z" }, { status: 201 });
      }),
      http.delete(`*/api/workspaces/${workspaceToken}/api-keys/k1`, () => {
        keys = keys.map((key) => ({ ...key, revokedAt: "2026-11-23T01:00:00Z" }));
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/settings`);

    expect(await screen.findByText("Nenhuma chave")).toBeInTheDocument();
    await user.type(screen.getByLabelText("Nome da chave"), "CI");
    await user.click(screen.getByRole("button", { name: "Criar chave" }));

    expect(await screen.findByTestId("new-api-key")).toHaveTextContent("rfk_abcd_SECRET");
    expect(screen.getByText(/não será mostrada de novo/)).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Copiar chave" }));
    expect(await navigator.clipboard.readText()).toBe("rfk_abcd_SECRET");

    const table = await screen.findByRole("table", { name: "Chaves de API" });
    expect(within(table).getByText("rfk_abcd…")).toBeInTheDocument();
    expect(within(table).getByText("Nunca")).toBeInTheDocument();
    expect(within(table).queryByText("rfk_abcd_SECRET")).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Já guardei" }));
    expect(screen.queryByText("rfk_abcd_SECRET")).not.toBeInTheDocument();

    await user.click(within(table).getByRole("button", { name: "Revogar CI" }));
    expect(await within(table).findByText("Revogada")).toBeInTheDocument();
  });

  it("deletes the workspace only after confirming", async () => {
    let deleted = false;
    server.use(
      http.get("*/api/workspaces", () =>
        HttpResponse.json({ items: deleted ? [] : [{ token: workspaceToken, role: "owner", createdAt: "2026-11-01T00:00:00Z", joinedAt: "2026-11-01T00:00:00Z" }] }),
      ),
      membersWith("owner"),
      http.get(`*/api/workspaces/${workspaceToken}/api-keys`, () => HttpResponse.json({ items: [] })),
      http.delete(`*/api/workspaces/${workspaceToken}`, () => {
        deleted = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/settings`);

    await user.click(await screen.findByRole("button", { name: "Apagar workspace" }));
    const confirm = screen.getByRole("button", { name: "Apagar definitivamente" });
    expect(confirm).toBeDisabled();
    await user.type(screen.getByLabelText(/para confirmar/), "apagar");
    await user.click(confirm);

    expect(await screen.findByRole("heading", { name: "Seus workspaces" })).toBeInTheDocument();
    expect(deleted).toBe(true);
  });

  it("handles a 403 from the API", async () => {
    server.use(
      workspacesAs("owner"),
      membersWith("owner"),
      http.get(`*/api/workspaces/${workspaceToken}/api-keys`, () =>
        HttpResponse.json({ status: 403, detail: "Only the owner can do this.", code: "workspaces.owner_only" }, { status: 403 }),
      ),
    );
    renderApp(`/w/${workspaceToken}/settings`);
    expect(await screen.findByText("Só o dono do workspace pode criar, ver e revogar chaves de API.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Criar chave" })).not.toBeInTheDocument();
  });
});

describe("settings as member", () => {
  it("hides owner actions and lets the member leave", async () => {
    let left: string | undefined;
    server.use(
      workspacesAs("member"),
      membersWith("member"),
      http.delete(`*/api/workspaces/${workspaceToken}/members/:userId`, ({ params }) => {
        left = params.userId as string;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/settings`);

    const members = await screen.findByRole("list", { name: "Membros" });
    expect(screen.queryByLabelText("E-mail de um usuário do RelayFox")).not.toBeInTheDocument();
    expect(within(members).queryByRole("button", { name: /Remover/ })).not.toBeInTheDocument();
    expect(screen.getByText("Só o dono do workspace pode criar, ver e revogar chaves de API.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Apagar workspace" })).not.toBeInTheDocument();

    server.use(http.get("*/api/workspaces", () => HttpResponse.json({ items: [] })));
    await user.click(within(members).getByRole("button", { name: "Sair do workspace" }));
    expect(await screen.findByRole("heading", { name: "Seus workspaces" })).toBeInTheDocument();
    expect(left).toBe(testUser.id);
  });
});
