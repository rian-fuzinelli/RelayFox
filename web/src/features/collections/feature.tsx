import { FolderTree } from "lucide-react";
import { useState, type FormEvent } from "react";
import { Route, Routes, useNavigate, useParams } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import type { FeatureDefinition } from "@/features/registry";
import { Button, ErrorBanner, Input, PageHeader, Spinner, cn } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { useCollectionsMutation, useTree } from "./api";
import { CollectionsList } from "./CollectionsList";
import { RunDetailPage, Runner } from "./Runner";
import { TreeView } from "./TreeView";
import { VariablesEditor } from "./VariablesEditor";

const tabs = [
  { id: "tree", label: "Árvore" },
  { id: "variables", label: "Variáveis" },
  { id: "runs", label: "Runner" },
] as const;

function CollectionDetail() {
  const { token } = useWorkspace();
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const tree = useTree(id);
  const [tab, setTab] = useState<(typeof tabs)[number]["id"]>("tree");
  const [renaming, setRenaming] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleteRequests, setDeleteRequests] = useState(false);

  const rename = useCollectionsMutation(async (t, name: string) =>
    unwrap(await api.PUT("/api/workspaces/{token}/collections/{id}", { params: { path: { token: t, id } }, body: { name } })),
  );
  const remove = useCollectionsMutation(async (t, deleteRequests: boolean) =>
    unwrap(await api.DELETE("/api/workspaces/{token}/collections/{id}", { params: { path: { token: t, id }, query: { deleteRequests } } })),
  );

  if (tree.isPending) return <div className="p-8"><Spinner /></div>;
  if (tree.isError) return <div className="p-8"><ErrorBanner message={messageOf(tree.error)} /></div>;

  function submitRename(event: FormEvent) {
    event.preventDefault();
    if (renaming?.trim()) rename.mutate(renaming.trim(), { onSuccess: () => setRenaming(null) });
  }

  return (
    <div className="p-8">
      {renaming === null ? (
        <PageHeader
          title={tree.data.name}
          description="Collection"
          actions={
            <>
              <Button variant="secondary" onClick={() => setRenaming(tree.data.name)}>Renomear</Button>
              <Button variant="danger" onClick={() => setConfirmDelete(true)}>Excluir</Button>
            </>
          }
        />
      ) : (
        <form onSubmit={submitRename} className="mb-6 flex flex-wrap items-center gap-2" aria-label="Renomear collection">
          <label htmlFor="collection-rename" className="text-sm font-medium">Nome</label>
          <Input id="collection-rename" className="w-72" value={renaming} onChange={(e) => setRenaming(e.target.value)} autoFocus required />
          <Button type="submit" busy={rename.isPending}>Salvar</Button>
          <Button variant="ghost" onClick={() => { setRenaming(null); rename.reset(); }}>Cancelar</Button>
        </form>
      )}
      {rename.isError && <div className="mb-4"><ErrorBanner message={messageOf(rename.error)} /></div>}
      {confirmDelete && (
        <div role="alertdialog" aria-label="Excluir collection" className="mb-6 flex flex-wrap items-center gap-3 rounded-md border border-danger/40 bg-danger/10 px-4 py-3 text-sm">
          <span>Excluir “{tree.data.name}” e todas as pastas?</span>
          <label className="flex items-center gap-1.5">
            <input type="checkbox" checked={deleteRequests} onChange={(e) => setDeleteRequests(e.target.checked)} />
            Excluir também os requests salvos (senão eles ficam soltos)
          </label>
          <Button
            variant="danger"
            busy={remove.isPending}
            onClick={() => remove.mutate(deleteRequests, { onSuccess: () => void navigate(`/w/${token}/collections`) })}
          >
            Confirmar exclusão
          </Button>
          <Button variant="ghost" onClick={() => setConfirmDelete(false)}>Cancelar</Button>
          {remove.isError && <ErrorBanner message={messageOf(remove.error)} />}
        </div>
      )}

      <div role="tablist" aria-label="Seções da collection" className="mb-4 flex gap-1 border-b border-border">
        {tabs.map((t) => (
          <button
            key={t.id}
            type="button"
            role="tab"
            id={`tab-${t.id}`}
            aria-selected={tab === t.id}
            aria-controls={`panel-${t.id}`}
            onClick={() => setTab(t.id)}
            className={cn("-mb-px border-b-2 px-3 py-2 text-sm", tab === t.id ? "border-accent font-medium" : "border-transparent text-fg-muted hover:text-fg")}
          >
            {t.label}
          </button>
        ))}
      </div>
      <div role="tabpanel" id={`panel-${tab}`} aria-labelledby={`tab-${tab}`}>
        {tab === "tree" && <TreeView collectionId={id} />}
        {tab === "variables" && <VariablesEditor collectionId={id} />}
        {tab === "runs" && <Runner collectionId={id} />}
      </div>
    </div>
  );
}

function CollectionsFeature() {
  return (
    <Routes>
      <Route index element={<CollectionsList />} />
      <Route path=":id" element={<CollectionDetail />} />
      <Route path=":id/runs/:runId" element={<RunDetailPage />} />
    </Routes>
  );
}

export const feature: FeatureDefinition = {
  id: "collections",
  label: "Collections",
  icon: FolderTree,
  order: 30,
  component: CollectionsFeature,
};
