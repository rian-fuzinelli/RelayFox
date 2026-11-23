import { useQuery } from "@tanstack/react-query";
import { createContext, useContext, type ReactNode } from "react";
import { Navigate, useParams } from "react-router";
import { api } from "@/api/client";
import { ApiError, unwrap } from "@/api/errors";
import { ErrorBanner, Spinner } from "@/ui";

export type WorkspaceInfo = { token: string; role: string };

const WorkspaceContext = createContext<WorkspaceInfo | null>(null);

/** The current workspace (token for API paths, and your role in it). Only valid under /w/:token. */
export function useWorkspace(): WorkspaceInfo {
  const workspace = useContext(WorkspaceContext);
  if (!workspace) {
    throw new Error("useWorkspace must be used inside a workspace route.");
  }

  return workspace;
}

export function useMyWorkspaces() {
  return useQuery({
    queryKey: ["workspaces"],
    queryFn: async () => unwrap(await api.GET("/api/workspaces")).items,
  });
}

export function WorkspaceScope({ children }: { children: ReactNode }) {
  const { token = "" } = useParams();
  const workspaces = useMyWorkspaces();

  if (workspaces.isPending) {
    return <div className="p-8"><Spinner /></div>;
  }

  if (workspaces.isError) {
    return <div className="p-8"><ErrorBanner message={workspaces.error instanceof ApiError ? workspaces.error.message : "Não foi possível carregar os workspaces."} /></div>;
  }

  const workspace = workspaces.data.find((item) => item.token === token);
  if (!workspace) {
    return <Navigate to="/app" replace />;
  }

  return <WorkspaceContext.Provider value={{ token: workspace.token, role: workspace.role }}>{children}</WorkspaceContext.Provider>;
}
