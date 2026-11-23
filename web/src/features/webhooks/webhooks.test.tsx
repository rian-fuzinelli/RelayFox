import { act, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";
import type { CapturedMessage } from "./InspectorPage";

const hub = vi.hoisted(() => ({ listeners: new Map<string, (message: unknown) => void>(), args: [] as (string | null)[] }));
vi.mock("@/realtime/hub", () => ({
  useHubSubscription: (options: { eventName: string; subscribeArg: string | null; onMessage: (m: unknown) => void }) => {
    hub.listeners.set(options.eventName, options.onMessage);
    hub.args.push(options.subscribeArg);
    return "connected";
  },
}));

const inboxToken = "inb_tokenBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";
const expiresAt = "2099-01-01T00:00:00Z";

beforeEach(() => {
  hub.listeners.clear();
  hub.args = [];
  signIn();
});

const publicUrl = `https://hooks.relayfox.test/in/${inboxToken}`;

const inboxDetail = http.get(`*/api/inboxes/${inboxToken}`, () =>
  HttpResponse.json({ token: inboxToken, url: publicUrl, createdAt: "2026-11-23T00:00:00Z", expiresAt, isExpired: false, eventCount: 1 }),
);

describe("inboxes", () => {
  it("creates an inbox, links it to the workspace and lists it", async () => {
    let linked = false;
    let createBody: unknown;
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}/inboxes`, () =>
        HttpResponse.json({ items: linked ? [{ inboxId: "i1", inboxToken, url: publicUrl, linkedAt: "2026-11-23T00:00:00Z", expiresAt }] : [] }),
      ),
      http.post("*/api/inboxes", async ({ request }) => {
        createBody = await request.json();
        return HttpResponse.json({ token: inboxToken, url: `http://x/in/${inboxToken}`, createdAt: "2026-11-23T00:00:00Z", expiresAt }, { status: 201 });
      }),
      http.put(`*/api/workspaces/${workspaceToken}/inboxes/${inboxToken}`, () => {
        linked = true;
        return HttpResponse.json({ inboxId: "i1", inboxToken, url: publicUrl, linkedAt: "2026-11-23T00:00:00Z", expiresAt });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/webhooks`);

    expect(await screen.findByText("Nenhuma inbox vinculada")).toBeInTheDocument();
    await user.type(screen.getByLabelText("Validade em minutos (opcional)"), "60");
    await user.click(screen.getByRole("button", { name: "Criar inbox" }));

    const list = await screen.findByRole("list", { name: "Inboxes vinculadas" });
    expect(createBody).toEqual({ ttlMinutes: 60 });
    // The URL comes from the API (its public host), not from the page origin.
    expect(within(list).getByText(publicUrl)).toBeInTheDocument();
    expect(within(list).getByRole("link", { name: "Ver eventos" })).toHaveAttribute("href", `/w/${workspaceToken}/webhooks/inboxes/${inboxToken}`);

    await user.click(within(list).getByRole("button", { name: `Copiar URL de ${inboxToken}` }));
    expect(await navigator.clipboard.readText()).toBe(publicUrl);
  });

  it("unlinks an inbox", async () => {
    let unlinked = false;
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}/inboxes`, () =>
        HttpResponse.json({ items: unlinked ? [] : [{ inboxId: "i1", inboxToken, url: publicUrl, linkedAt: "2026-11-23T00:00:00Z", expiresAt }] }),
      ),
      http.delete(`*/api/workspaces/${workspaceToken}/inboxes/${inboxToken}`, () => {
        unlinked = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/webhooks`);

    await user.click(await screen.findByRole("button", { name: `Desvincular ${inboxToken}` }));
    expect(await screen.findByText("Nenhuma inbox vinculada")).toBeInTheDocument();
  });
});

describe("event inspector", () => {
  const summary = { id: "e1", receivedAt: "2026-11-23T10:00:00Z", method: "POST", path: "/stripe", contentType: "application/json", sizeBytes: 11, sourceIp: "203.0.113.4" };

  it("lists events, pages with the cursor and adds live messages on top", async () => {
    const cursors: (string | null)[] = [];
    server.use(
      myWorkspaces,
      inboxDetail,
      http.get(`*/api/inboxes/${inboxToken}/events`, ({ request }) => {
        const cursor = new URL(request.url).searchParams.get("Cursor");
        cursors.push(cursor);
        return cursor
          ? HttpResponse.json({ items: [{ ...summary, id: "e0", path: "/older" }], nextCursor: null })
          : HttpResponse.json({ items: [summary], nextCursor: "c2" });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/webhooks/inboxes/${inboxToken}`);

    const list = await screen.findByRole("list", { name: "Lista de eventos" });
    expect(within(list).getByText("/stripe")).toBeInTheDocument();
    expect(hub.args).toContain(inboxToken);
    expect(screen.getByText("Ao vivo")).toBeInTheDocument();
    expect(await screen.findAllByText(publicUrl)).not.toHaveLength(0);

    await user.click(screen.getByRole("button", { name: "Carregar mais" }));
    expect(await within(list).findByText("/older")).toBeInTheDocument();
    expect(cursors).toEqual([null, "c2"]);
    expect(screen.queryByRole("button", { name: "Carregar mais" })).not.toBeInTheDocument();

    const live: CapturedMessage = { ...summary, id: "e2", path: "/live", inboxToken };
    act(() => hub.listeners.get("EventCaptured")?.(live));
    act(() => hub.listeners.get("EventCaptured")?.(live));

    await waitFor(() => {
      const paths = within(list).getAllByRole("button").map((button) => button.querySelector(".font-mono")?.textContent);
      expect(paths).toEqual(["/live", "/stripe", "/older"]);
    });
  });

  it("shows the event detail and replays it", async () => {
    let replayBody: unknown;
    server.use(
      myWorkspaces,
      inboxDetail,
      http.get(`*/api/inboxes/${inboxToken}/events`, () => HttpResponse.json({ items: [summary], nextCursor: null })),
      http.get(`*/api/inboxes/${inboxToken}/events/e1`, () =>
        HttpResponse.json({
          ...summary,
          queryString: "?a=1",
          query: { a: ["1"] },
          headers: { "Content-Type": ["application/json"], "X-Tag": ["a", "b"] },
          bodyFormat: "json",
          body: '{"ok":true}',
          bodyBase64: "",
          metadata: { protocol: "HTTP/1.1", scheme: "http", host: "localhost", userAgent: null },
        }),
      ),
      http.post(`*/api/workspaces/${workspaceToken}/replays/events`, async ({ request }) => {
        replayBody = await request.json();
        return HttpResponse.json(
          {
            id: "r1",
            source: { kind: "event", id: "e1", inboxToken },
            executionId: "x1",
            executionUrl: `/api/workspaces/${workspaceToken}/executions/x1`,
            method: "POST",
            url: "https://dest/hooks/stripe?a=1",
            environment: null,
            outcome: "success",
            statusCode: 200,
            durationMs: 41,
            overrides: {},
            createdAt: "2026-11-23T10:01:00Z",
          },
          { status: 201 },
        );
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/webhooks/inboxes/${inboxToken}`);

    await user.click(await screen.findByRole("button", { name: /\/stripe/ }));
    expect(await screen.findByText("203.0.113.4")).toBeInTheDocument();
    expect(screen.getByText("a, b")).toBeInTheDocument();
    expect(screen.getByTestId("event-body")).toHaveTextContent('{ "ok": true }');

    await user.type(screen.getByLabelText("URL de destino"), "https://dest/hooks");
    await user.type(screen.getByLabelText(/Headers a definir/), "X-Debug: 1");
    await user.click(screen.getByRole("button", { name: "Reenviar" }));

    expect(await screen.findByText("https://dest/hooks/stripe?a=1", { exact: false })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "ver na Timeline" })).toBeInTheDocument();
    expect(replayBody).toMatchObject({
      inboxToken,
      eventId: "e1",
      targetUrl: "https://dest/hooks",
      preservePath: true,
      overrides: { headers: { set: { "X-Debug": ["1"] }, remove: null }, body: null },
    });
  });
});
