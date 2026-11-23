import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, type Schemas } from "@/api/client";
import { unwrap } from "@/api/errors";
import { useWorkspace } from "@/workspaces/workspace";

export type TreeNode = Schemas["TreeNodeResponse"];
export type Tree = Schemas["TreeResponse"];
export type Variable = Schemas["VariableDto"];
export type Run = Schemas["RunResponse"];
export type RunSummary = Schemas["RunSummary"];

export const keys = {
  all: (token: string) => ["collections", token] as const,
  list: (token: string) => ["collections", token, "list"] as const,
  tree: (token: string, id: string) => ["collections", token, "tree", id] as const,
  variables: (token: string, id: string) => ["collections", token, "variables", id] as const,
  runs: (token: string, id: string) => ["collections", token, "runs", id] as const,
  run: (token: string, runId: string) => ["collections", token, "run", runId] as const,
  unassigned: (token: string) => ["collections", token, "unassigned"] as const,
  environments: (token: string) => ["collections", token, "environments"] as const,
};

export function useCollections() {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.list(token),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/collections", { params: { path: { token } } })).items,
  });
}

export function useTree(id: string) {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.tree(token, id),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/collections/{id}/tree", { params: { path: { token, id } } })),
  });
}

export function useUnassignedRequests() {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.unassigned(token),
    queryFn: async () =>
      unwrap(await api.GET("/api/workspaces/{token}/requests", { params: { path: { token }, query: { unassigned: true } } })).items,
  });
}

export function useEnvironments() {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.environments(token),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/environments", { params: { path: { token } } })).items,
  });
}

export function useVariables(id: string) {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.variables(token, id),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/collections/{id}/variables", { params: { path: { token, id } } })),
  });
}

export function useRuns(id: string) {
  const { token } = useWorkspace();
  return useInfiniteQuery({
    queryKey: keys.runs(token, id),
    initialPageParam: undefined as string | undefined,
    queryFn: async ({ pageParam }) =>
      unwrap(
        await api.GET("/api/workspaces/{token}/collections/{id}/runs", {
          params: { path: { token, id }, query: pageParam ? { Cursor: pageParam, Limit: 20 } : { Limit: 20 } },
        }),
      ),
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  });
}

export function useRun(runId: string) {
  const { token } = useWorkspace();
  return useQuery({
    queryKey: keys.run(token, runId),
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/runs/{runId}", { params: { path: { token, runId } } })),
  });
}

/** A mutation that refreshes everything this feature has cached once it settles. */
export function useCollectionsMutation<TVars, TResult>(fn: (token: string, vars: TVars) => Promise<TResult>) {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (vars: TVars) => fn(token, vars),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.all(token) }),
  });
}

/** Folders of a tree, flattened with their depth (for pickers). */
export function flattenFolders(nodes: TreeNode[], depth = 0): { id: string; name: string; depth: number }[] {
  return nodes.flatMap((node) =>
    node.type === "folder" ? [{ id: node.id, name: node.name, depth }, ...flattenFolders(node.children ?? [], depth + 1)] : [],
  );
}

/** Ids of a folder and everything inside it (a folder cannot move into itself). */
export function descendantIds(node: TreeNode): Set<string> {
  const ids = new Set<string>([node.id]);
  for (const child of node.children ?? []) {
    if (child.type === "folder") descendantIds(child).forEach((id) => ids.add(id));
  }
  return ids;
}

export function formatDate(value: string | null | undefined) {
  return value ? new Date(value).toLocaleString("pt-BR") : "—";
}
