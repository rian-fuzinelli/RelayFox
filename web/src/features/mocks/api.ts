import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, type Schemas } from "@/api/client";
import { unwrap } from "@/api/errors";
import { useWorkspace } from "@/workspaces/workspace";

export type Rule = Schemas["RuleResponse"];
export type RuleBody = Schemas["RuleBody"];
export type CallSummary = Schemas["CallSummary"];

export const keys = {
  all: (token: string) => ["mocks", token] as const,
  list: (token: string) => ["mocks", token, "list"] as const,
  mock: (token: string, id: string) => ["mocks", token, "mock", id] as const,
  rules: (token: string, id: string) => ["mocks", token, "rules", id] as const,
  calls: (token: string, id: string) => ["mocks", token, "calls", id] as const,
  call: (token: string, id: string, callId: string) => ["mocks", token, "call", id, callId] as const,
  environments: (token: string) => ["mocks", token, "environments"] as const,
};

export const CALLS_PAGE_SIZE = 25;

export function useMocks() {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.list(token),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/mocks", { params: { path: { token } } })).items,
  });
}

export function useMock(id: string) {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.mock(token, id),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/mocks/{id}", { params: { path: { token, id } } })),
  });
}

export function useRules(id: string) {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.rules(token, id),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/mocks/{id}/rules", { params: { path: { token, id } } })).items,
  });
}

export function useCalls(id: string) {
  const { token } = useWorkspace();
  return useInfiniteQuery({
    queryKey: keys.calls(token, id),
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ pageParam }) =>
      unwrap(
        await api.GET("/api/workspaces/{token}/mocks/{id}/calls", {
          params: { path: { token, id }, query: pageParam ? { Cursor: pageParam, Limit: CALLS_PAGE_SIZE } : { Limit: CALLS_PAGE_SIZE } },
        }),
      ),
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  });
}

export function useCall(id: string, callId: string) {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.call(token, id, callId),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/mocks/{id}/calls/{callId}", { params: { path: { token, id, callId } } })),
  });
}

export function useEnvironments() {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.environments(token),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/environments", { params: { path: { token } } })).items,
  });
}

export function useMocksMutation<TVars, TResult>(fn: (token: string, vars: TVars) => Promise<TResult>) {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (vars: TVars) => fn(token, vars),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.all(token) }),
  });
}

/** "Name: value" lines → map. Lines without a colon are ignored. */
export function parseLines(text: string): Record<string, string[]> {
  const result: Record<string, string[]> = {};
  for (const line of text.split("\n")) {
    const index = line.indexOf(":");
    if (index <= 0) continue;
    const name = line.slice(0, index).trim();
    if (!name) continue;
    (result[name] ??= []).push(line.slice(index + 1).trim());
  }
  return result;
}

export function single(map: Record<string, string[]>): Record<string, string> {
  return Object.fromEntries(Object.entries(map).map(([k, v]) => [k, v[v.length - 1] ?? ""]));
}

export function toLines(map: Record<string, string | string[]> | null | undefined): string {
  if (!map) return "";
  return Object.entries(map)
    .flatMap(([name, value]) => (Array.isArray(value) ? value : [value]).map((v) => `${name}: ${v}`))
    .join("\n");
}

export function formatDate(value: string | null | undefined) {
  return value ? new Date(value).toLocaleString("pt-BR") : "—";
}
