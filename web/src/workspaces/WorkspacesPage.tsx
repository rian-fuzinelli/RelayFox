import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { Link, useNavigate } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, PageHeader, Spinner } from "@/ui";
import { useMyWorkspaces } from "./workspace";

const dateFormat = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium" });

export function WorkspacesPage() {
  const workspaces = useMyWorkspaces();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const create = useMutation({
    mutationFn: async () => unwrap(await api.POST("/api/workspaces")),
    onSuccess: async (created) => {
      await queryClient.invalidateQueries({ queryKey: ["workspaces"] });
      void navigate(`/w/${created.token}`);
    },
  });

  const createButton = (
    <Button onClick={() => create.mutate()} busy={create.isPending}>
      <Plus className="size-4" aria-hidden /> Novo workspace
    </Button>
  );

  return (
    <div className="mx-auto max-w-3xl p-8">
      <PageHeader title="Seus workspaces" description="Cada workspace tem os próprios requests, environments, mocks e histórico." actions={createButton} />
      {create.isError && <div className="mb-4"><ErrorBanner message={messageOf(create.error)} /></div>}
      {workspaces.isPending && <Spinner />}
      {workspaces.isError && <ErrorBanner message={messageOf(workspaces.error)} />}
      {workspaces.data?.length === 0 && (
        <EmptyState title="Nenhum workspace ainda" description="Crie o primeiro para começar a testar APIs e webhooks." action={createButton} />
      )}
      {workspaces.data && workspaces.data.length > 0 && (
        <ul className="flex flex-col gap-3">
          {workspaces.data.map((workspace) => (
            <li key={workspace.token}>
              <Link to={`/w/${workspace.token}`} className="block">
                <Card className="flex items-center justify-between transition hover:border-accent">
                  <div>
                    <p className="font-mono text-sm">{workspace.token.slice(0, 12)}…</p>
                    <p className="mt-1 text-xs text-fg-muted">Criado em {dateFormat.format(new Date(workspace.createdAt))}</p>
                  </div>
                  <Badge tone={workspace.role === "owner" ? "accent" : "neutral"}>{workspace.role === "owner" ? "dono" : "membro"}</Badge>
                </Card>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
