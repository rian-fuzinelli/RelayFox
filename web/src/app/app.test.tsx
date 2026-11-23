import { screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { api } from "@/api/client";
import { sessionStore } from "@/auth/session";
import { features } from "@/features/registry";
import { renderApp } from "@/test/render";
import { authResponse, http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";

describe("authentication", () => {
  it("sends signed-out users to the login page", async () => {
    renderApp("/app");
    expect(await screen.findByRole("heading", { name: "Entrar no RelayFox" })).toBeInTheDocument();
  });

  it("logs in and lands on the workspace list", async () => {
    let body: unknown;
    server.use(
      http.post("*/api/auth/login", async ({ request }) => {
        body = await request.json();
        return HttpResponse.json(authResponse());
      }),
      myWorkspaces,
    );
    const { user } = renderApp("/app");

    await user.type(await screen.findByLabelText("E-mail"), "dev@relayfox.test");
    await user.type(screen.getByLabelText("Senha"), "correct-horse-battery");
    await user.click(screen.getByRole("button", { name: "Entrar" }));

    expect(await screen.findByRole("heading", { name: "Seus workspaces" })).toBeInTheDocument();
    expect(body).toEqual({ email: "dev@relayfox.test", password: "correct-horse-battery" });
    expect(localStorage.getItem("relayfox.refreshToken")).toBe("refresh-1");
  });

  it("shows the API error on wrong credentials", async () => {
    server.use(
      http.post("*/api/auth/login", () =>
        HttpResponse.json({ status: 401, detail: "Email or password is incorrect.", code: "auth.invalid_credentials" }, { status: 401 }),
      ),
    );
    const { user } = renderApp("/login");

    await user.type(screen.getByLabelText("E-mail"), "dev@relayfox.test");
    await user.type(screen.getByLabelText("Senha"), "wrong-password-1");
    await user.click(screen.getByRole("button", { name: "Entrar" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Email or password is incorrect.");
  });
});

describe("api client", () => {
  it("refreshes once on 401 and retries with the new token", async () => {
    sessionStore.accept(authResponse("expired", "refresh-1"));
    const seen: (string | null)[] = [];
    let refreshCalls = 0;
    server.use(
      http.get("*/api/workspaces", ({ request }) => {
        seen.push(request.headers.get("Authorization"));
        return request.headers.get("Authorization") === "Bearer fresh"
          ? HttpResponse.json({ items: [] })
          : new HttpResponse(null, { status: 401 });
      }),
      http.post("*/api/auth/refresh", async ({ request }) => {
        refreshCalls++;
        expect(await request.json()).toEqual({ refreshToken: "refresh-1" });
        return HttpResponse.json(authResponse("fresh", "refresh-2"));
      }),
    );

    const [first, second] = await Promise.all([api.GET("/api/workspaces"), api.GET("/api/workspaces")]);

    expect(first.response.status).toBe(200);
    expect(second.response.status).toBe(200);
    expect(refreshCalls).toBe(1);
    expect(seen.filter((header) => header === "Bearer expired")).toHaveLength(2);
    expect(localStorage.getItem("relayfox.refreshToken")).toBe("refresh-2");
  });

  it("signs out when the refresh token is rejected", async () => {
    sessionStore.accept(authResponse("expired", "revoked"));
    server.use(
      http.get("*/api/workspaces", () => new HttpResponse(null, { status: 401 })),
      http.post("*/api/auth/refresh", () => new HttpResponse(null, { status: 401 })),
    );

    const result = await api.GET("/api/workspaces");

    expect(result.response.status).toBe(401);
    expect(sessionStore.getSnapshot()).toBeNull();
    expect(localStorage.getItem("relayfox.refreshToken")).toBeNull();
  });
});

describe("workspaces", () => {
  it("creates a workspace and opens it", async () => {
    signIn();
    let created = false;
    server.use(
      http.get("*/api/workspaces", () =>
        HttpResponse.json({
          items: created ? [{ token: workspaceToken, role: "owner", createdAt: "2026-11-23T00:00:00Z", joinedAt: "2026-11-23T00:00:00Z" }] : [],
        }),
      ),
      http.post("*/api/workspaces", () => {
        created = true;
        return HttpResponse.json({ token: workspaceToken, createdAt: "2026-11-23T00:00:00Z" }, { status: 201 });
      }),
      http.get(`*/api/workspaces/${workspaceToken}`, () =>
        HttpResponse.json({ token: workspaceToken, createdAt: "2026-11-23T00:00:00Z", savedRequestCount: 3, executionCount: 7 }),
      ),
    );
    const { user } = renderApp("/app");

    expect(await screen.findByText("Nenhum workspace ainda")).toBeInTheDocument();
    const [createButton] = screen.getAllByRole("button", { name: /Novo workspace/ });
    expect(createButton).toBeDefined();
    await user.click(createButton as HTMLElement);

    expect(await screen.findByRole("heading", { name: "Visão geral" })).toBeInTheDocument();
    expect(await screen.findByText("7")).toBeInTheDocument();
  });

  it("redirects away from a workspace you are not in", async () => {
    signIn();
    server.use(myWorkspaces);
    renderApp("/w/someone-elses-workspace/overview");

    expect(await screen.findByRole("heading", { name: "Seus workspaces" })).toBeInTheDocument();
  });

  it("lists every registered feature in the sidebar", async () => {
    signIn();
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}`, () =>
        HttpResponse.json({ token: workspaceToken, createdAt: "2026-11-23T00:00:00Z", savedRequestCount: 0, executionCount: 0 }),
      ),
    );
    renderApp(`/w/${workspaceToken}`);

    const nav = await screen.findByRole("navigation", { name: "Seções do workspace" });
    await waitFor(() => expect(nav.querySelectorAll("a")).toHaveLength(features.length));
    expect(features.map((feature) => feature.id)).toContain("overview");
  });
});
