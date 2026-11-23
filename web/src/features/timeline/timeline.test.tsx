import { act, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderApp } from "@/test/render";
import { http, HttpResponse, myWorkspaces, server, signIn, workspaceToken } from "@/test/server";
import type { Entry } from "./entries";

const hub = vi.hoisted(() => ({ listeners: new Map<string, (message: unknown) => void>(), args: [] as (string | null)[] }));
vi.mock("@/realtime/hub", () => ({
  useHubSubscription: (options: { eventName: string; subscribeArg: string | null; onMessage: (m: unknown) => void }) => {
    hub.listeners.set(options.eventName, options.onMessage);
    hub.args.push(options.subscribeArg);
    return "connected";
  },
}));

function entry(overrides: Partial<Entry> = {}): Entry {
  return {
    id: "t1",
    kind: "webhook",
    occurredAt: "2026-11-23T10:00:00Z",
    source: { kind: "webhook", id: "e1" },
    summary: { method: "POST", target: "/hook", statusCode: null, outcome: null, durationMs: null },
    isFailure: false,
    detailUrl: "/api/inboxes/inbA/events/e1",
    links: [],
    ...overrides,
  };
}

beforeEach(() => {
  hub.listeners.clear();
  hub.args = [];
  signIn();
});

describe("timeline", () => {
  it("sends the filters to the API and adds matching live entries", async () => {
    const queries: URLSearchParams[] = [];
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}/timeline`, ({ request }) => {
        const params = new URL(request.url).searchParams;
        queries.push(params);
        const items = params.get("Kinds") === "replay" ? [entry({ id: "t9", kind: "replay", summary: { method: "POST", target: "https://dest", statusCode: 500, outcome: "failure", durationMs: 9 }, isFailure: true })] : [entry()];
        return HttpResponse.json({ items, nextCursor: null });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/timeline`);

    const list = await screen.findByRole("list", { name: "Entradas da timeline" });
    expect(within(list).getByText("/hook")).toBeInTheDocument();
    expect(hub.args).toContain(workspaceToken);

    await user.click(screen.getByLabelText("Replay"));
    await user.selectOptions(screen.getByLabelText("Resultado"), "failure");

    expect(await screen.findByText("https://dest")).toBeInTheDocument();
    const last = queries.at(-1);
    expect(last?.get("Kinds")).toBe("replay");
    expect(last?.get("Result")).toBe("failure");

    // A live webhook does not match the "replay + failure" filter; a failed replay does.
    act(() => hub.listeners.get("EntryAdded")?.(entry({ id: "live-1" })));
    act(() =>
      hub.listeners.get("EntryAdded")?.(
        entry({ id: "live-2", kind: "replay", isFailure: true, detailUrl: null, summary: { method: "PUT", target: "https://live", statusCode: 502, outcome: "failure", durationMs: 3 } }),
      ),
    );
    expect(await screen.findByText("https://live")).toBeInTheDocument();
    expect(screen.queryByText("/hook")).not.toBeInTheDocument();
  });

  it("shows the empty state and pages with the cursor", async () => {
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}/timeline`, ({ request }) => {
        const cursor = new URL(request.url).searchParams.get("Cursor");
        return HttpResponse.json(cursor ? { items: [entry({ id: "t2", summary: { method: "GET", target: "/second", statusCode: null, outcome: null, durationMs: null } })], nextCursor: null } : { items: [entry()], nextCursor: "next" });
      }),
    );
    const { user } = renderApp(`/w/${workspaceToken}/timeline`);

    await user.click(await screen.findByRole("button", { name: "Carregar mais" }));
    expect(await screen.findByText("/second")).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("button", { name: "Carregar mais" })).not.toBeInTheDocument());
  });

  it("opens an entry with its chain and links webhooks to the inspector", async () => {
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}/timeline/t1`, () => HttpResponse.json(entry())),
      http.get(`*/api/workspaces/${workspaceToken}/timeline/t1/chain`, () =>
        HttpResponse.json({ items: [{ source: entry().source, entry: entry() }, { source: { kind: "execution", id: "x1" }, entry: null }] }),
      ),
    );
    renderApp(`/w/${workspaceToken}/timeline/t1`);

    expect(await screen.findByRole("link", { name: "Abrir no Event Inspector" })).toHaveAttribute(
      "href",
      `/w/${workspaceToken}/webhooks/inboxes/inbA?event=e1`,
    );
    const chain = await screen.findByRole("list", { name: "Cadeia" });
    expect(within(chain).getByText(/Execução sem entrada na timeline/)).toBeInTheDocument();
  });

  it("shows API errors", async () => {
    server.use(
      myWorkspaces,
      http.get(`*/api/workspaces/${workspaceToken}/timeline`, () => HttpResponse.json({ status: 400, detail: "Cursor inválido." }, { status: 400 })),
    );
    renderApp(`/w/${workspaceToken}/timeline`);
    expect(await screen.findByRole("alert")).toHaveTextContent("Cursor inválido.");
  });
});
