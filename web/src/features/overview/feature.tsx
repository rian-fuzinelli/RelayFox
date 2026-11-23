import { useQuery } from "@tanstack/react-query";
import { LayoutDashboard } from "lucide-react";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import type { FeatureDefinition } from "@/features/registry";
import { Card, ErrorBanner, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";

/** Reference feature: shows the conventions every feature follows (query key, typed API call, states). */
function Overview() {
  const { token, role } = useWorkspace();
  const workspace = useQuery({
    queryKey: ["workspace", token],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}", { params: { path: { token } } })),
  });

  return (
    <div className="p-8">
      <PageHeader title="Visão geral" description={role === "owner" ? "Você é o dono deste workspace." : "Você é membro deste workspace."} />
      {workspace.isPending && <Spinner />}
      {workspace.isError && <ErrorBanner message={messageOf(workspace.error)} />}
      {workspace.data && (
        <dl className="grid gap-4 sm:grid-cols-2">
          <Card>
            <dt className="text-sm text-fg-muted">Requests salvos</dt>
            <dd className="mt-1 text-2xl font-semibold">{workspace.data.savedRequestCount}</dd>
          </Card>
          <Card>
            <dt className="text-sm text-fg-muted">Execuções</dt>
            <dd className="mt-1 text-2xl font-semibold">{workspace.data.executionCount}</dd>
          </Card>
        </dl>
      )}
    </div>
  );
}

export const feature: FeatureDefinition = {
  id: "overview",
  label: "Visão geral",
  icon: LayoutDashboard,
  order: 0,
  component: Overview,
};
