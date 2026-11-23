import { ArrowDown, ArrowUp, Check, FileText, Folder, FolderPlus, Pencil, Trash2, Unlink, X } from "lucide-react";
import { useState, type DragEvent, type FormEvent } from "react";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, Spinner, cn } from "@/ui";
import { descendantIds, flattenFolders, useCollectionsMutation, useTree, useUnassignedRequests, type TreeNode } from "./api";

const ROOT = "";
type DragItem = { type: "folder" | "request"; id: string };

/** Mutations used by the tree, sharing one error banner. */
function useTreeActions(collectionId: string) {
  const [error, setError] = useState<unknown>(null);
  const handlers = { onError: (e: unknown) => setError(e), onSuccess: () => setError(null) };

  const createFolder = useCollectionsMutation(async (token, body: { name: string; parentFolderId: string | null }) =>
    unwrap(
      await api.POST("/api/workspaces/{token}/collections/{id}/folders", {
        params: { path: { token, id: collectionId } },
        body: { ...body, position: null },
      }),
    ),
  );
  const renameFolder = useCollectionsMutation(async (token, v: { folderId: string; name: string }) =>
    unwrap(
      await api.PUT("/api/workspaces/{token}/collections/{id}/folders/{folderId}", {
        params: { path: { token, id: collectionId, folderId: v.folderId } },
        body: { name: v.name },
      }),
    ),
  );
  const moveFolder = useCollectionsMutation(async (token, v: { folderId: string; parentFolderId: string | null; position: number | null }) =>
    unwrap(
      await api.POST("/api/workspaces/{token}/collections/{id}/folders/{folderId}/move", {
        params: { path: { token, id: collectionId, folderId: v.folderId } },
        body: { parentFolderId: v.parentFolderId, position: v.position },
      }),
    ),
  );
  const deleteFolder = useCollectionsMutation(async (token, v: { folderId: string; deleteRequests: boolean }) =>
    unwrap(
      await api.DELETE("/api/workspaces/{token}/collections/{id}/folders/{folderId}", {
        params: { path: { token, id: collectionId, folderId: v.folderId }, query: { deleteRequests: v.deleteRequests } },
      }),
    ),
  );
  const place = useCollectionsMutation(async (token, v: { requestId: string; folderId: string | null; position: number | null }) =>
    unwrap(
      await api.PUT("/api/workspaces/{token}/requests/{requestId}/placement", {
        params: { path: { token, requestId: v.requestId } },
        body: { collectionId, folderId: v.folderId, position: v.position },
      }),
    ),
  );
  const unplace = useCollectionsMutation(async (token, requestId: string) =>
    unwrap(await api.DELETE("/api/workspaces/{token}/requests/{requestId}/placement", { params: { path: { token, requestId } } })),
  );

  return {
    error,
    clearError: () => setError(null),
    createFolder: (v: { name: string; parentFolderId: string | null }, onDone?: () => void) =>
      createFolder.mutate(v, { ...handlers, onSuccess: () => { setError(null); onDone?.(); } }),
    renameFolder: (v: { folderId: string; name: string }, onDone?: () => void) =>
      renameFolder.mutate(v, { ...handlers, onSuccess: () => { setError(null); onDone?.(); } }),
    moveFolder: (v: { folderId: string; parentFolderId: string | null; position: number | null }) => moveFolder.mutate(v, handlers),
    deleteFolder: (v: { folderId: string; deleteRequests: boolean }) => deleteFolder.mutate(v, handlers),
    place: (v: { requestId: string; folderId: string | null; position: number | null }) => place.mutate(v, handlers),
    unplace: (requestId: string) => unplace.mutate(requestId, handlers),
    busy: [createFolder, renameFolder, moveFolder, deleteFolder, place, unplace].some((m) => m.isPending),
  };
}

type Actions = ReturnType<typeof useTreeActions>;

export function TreeView({ collectionId }: { collectionId: string }) {
  const tree = useTree(collectionId);
  const actions = useTreeActions(collectionId);
  const [dropTarget, setDropTarget] = useState<string | null>(null);

  if (tree.isPending) return <Spinner label="Carregando a árvore" />;
  if (tree.isError) return <ErrorBanner message={messageOf(tree.error)} />;

  const folders = flattenFolders(tree.data.children);

  function drop(event: DragEvent, folderId: string | null) {
    event.preventDefault();
    setDropTarget(null);
    const raw = event.dataTransfer.getData("application/x-relayfox-node");
    if (!raw) return;
    const item = JSON.parse(raw) as DragItem;
    if (item.type === "folder") {
      if (item.id !== folderId) actions.moveFolder({ folderId: item.id, parentFolderId: folderId, position: null });
    } else {
      actions.place({ requestId: item.id, folderId, position: null });
    }
  }

  const dropProps = (folderId: string | null) => ({
    onDragOver: (event: DragEvent) => {
      if (event.dataTransfer.types.includes("application/x-relayfox-node")) {
        event.preventDefault();
        setDropTarget(folderId ?? ROOT);
      }
    },
    onDragLeave: () => setDropTarget(null),
    onDrop: (event: DragEvent) => drop(event, folderId),
  });

  return (
    <div className="flex flex-col gap-4">
      {actions.error != null && (
        <div className="flex items-start gap-2">
          <div className="flex-1"><ErrorBanner message={messageOf(actions.error)} /></div>
          <Button variant="ghost" aria-label="Fechar erro" onClick={actions.clearError}><X className="size-4" aria-hidden /></Button>
        </div>
      )}
      <div className="grid gap-4 lg:grid-cols-2">
        <NewFolderForm folders={folders} actions={actions} />
        <AddRequestForm folders={folders} actions={actions} />
      </div>
      <Card
        className={cn("p-2", dropTarget === ROOT && "ring-2 ring-accent")}
        {...dropProps(null)}
        aria-busy={actions.busy || undefined}
      >
        <p className="px-2 pb-2 text-xs text-fg-muted">
          Arraste itens para uma pasta (ou para cá, para a raiz). Pelo teclado, use as setas e o seletor “Mover para”.
        </p>
        {tree.data.children.length === 0 ? (
          <EmptyState title="Collection vazia" description="Crie uma pasta ou adicione um request salvo." />
        ) : (
          <ul role="tree" aria-label={`Árvore de ${tree.data.name}`} className="flex flex-col">
            <Nodes nodes={tree.data.children} parentId={null} depth={0} folders={folders} actions={actions} dropTarget={dropTarget} dropProps={dropProps} />
          </ul>
        )}
      </Card>
    </div>
  );
}

type NodesProps = {
  nodes: TreeNode[];
  parentId: string | null;
  depth: number;
  folders: { id: string; name: string; depth: number }[];
  actions: Actions;
  dropTarget: string | null;
  dropProps: (folderId: string | null) => Record<string, unknown>;
};

function Nodes(props: NodesProps) {
  const sorted = [...props.nodes].sort((a, b) => a.position - b.position);
  return sorted.map((node, index) => (
    <NodeRow key={node.id} {...props} node={node} index={index} count={sorted.length} />
  ));
}

function NodeRow({ node, index, count, parentId, depth, folders, actions, dropTarget, dropProps }: NodesProps & { node: TreeNode; index: number; count: number }) {
  const [editing, setEditing] = useState(false);
  const [name, setName] = useState(node.name);
  const [confirming, setConfirming] = useState(false);
  const [deleteRequests, setDeleteRequests] = useState(false);
  const isFolder = node.type === "folder";
  const blocked = isFolder ? descendantIds(node) : new Set<string>();

  function move(position: number) {
    if (isFolder) actions.moveFolder({ folderId: node.id, parentFolderId: parentId, position });
    else actions.place({ requestId: node.id, folderId: parentId, position });
  }

  function moveTo(value: string) {
    const target = value === ROOT ? null : value;
    if (isFolder) actions.moveFolder({ folderId: node.id, parentFolderId: target, position: null });
    else actions.place({ requestId: node.id, folderId: target, position: null });
  }

  function rename(event: FormEvent) {
    event.preventDefault();
    actions.renameFolder({ folderId: node.id, name: name.trim() }, () => setEditing(false));
  }

  function remove() {
    if (isFolder) setConfirming(true);
    else actions.unplace(node.id);
  }

  const iconButton = "inline-flex size-7 items-center justify-center rounded text-fg-muted hover:bg-surface-muted hover:text-fg disabled:opacity-30";

  return (
    <li role="treeitem" aria-expanded={isFolder ? true : undefined} aria-label={`${isFolder ? "Pasta" : "Request"} ${node.name}`} aria-selected={false}>
      <div
        draggable
        onDragStart={(event) => {
          event.dataTransfer.setData("application/x-relayfox-node", JSON.stringify({ type: isFolder ? "folder" : "request", id: node.id }));
          event.dataTransfer.effectAllowed = "move";
        }}
        {...(isFolder ? dropProps(node.id) : {})}
        className={cn(
          "group flex items-center gap-2 rounded px-2 py-1 hover:bg-surface-muted",
          isFolder && dropTarget === node.id && "ring-2 ring-accent",
        )}
        style={{ paddingLeft: `${depth * 1.25 + 0.5}rem` }}
      >
        {isFolder ? <Folder className="size-4 text-accent" aria-hidden /> : <FileText className="size-4 text-fg-muted" aria-hidden />}
        {editing ? (
          <form onSubmit={rename} className="flex items-center gap-1">
            <label htmlFor={`rename-${node.id}`} className="sr-only">Novo nome da pasta</label>
            <Input id={`rename-${node.id}`} value={name} onChange={(e) => setName(e.target.value)} className="h-7 w-48" autoFocus required />
            <button type="submit" className={iconButton} aria-label="Salvar nome"><Check className="size-4" aria-hidden /></button>
            <button type="button" className={iconButton} aria-label="Cancelar" onClick={() => { setEditing(false); setName(node.name); }}><X className="size-4" aria-hidden /></button>
          </form>
        ) : (
          <span className={cn("text-sm", isFolder && "font-medium")}>{node.name}</span>
        )}
        {!isFolder && node.method && <Badge tone="accent">{node.method}</Badge>}
        {!isFolder && node.url && <span className="min-w-0 flex-1 truncate font-mono text-xs text-fg-muted" title={node.url}>{node.url}</span>}
        <div className="ml-auto flex shrink-0 items-center gap-0.5">
          <button type="button" className={iconButton} disabled={index === 0} onClick={() => move(index - 1)} aria-label={`Subir ${node.name}`}>
            <ArrowUp className="size-4" aria-hidden />
          </button>
          <button type="button" className={iconButton} disabled={index === count - 1} onClick={() => move(index + 1)} aria-label={`Descer ${node.name}`}>
            <ArrowDown className="size-4" aria-hidden />
          </button>
          <label htmlFor={`move-${node.id}`} className="sr-only">Mover {node.name} para</label>
          <select
            id={`move-${node.id}`}
            className="h-7 rounded border border-border bg-surface px-1 text-xs"
            value=""
            onChange={(e) => moveTo(e.target.value)}
          >
            <option value="" disabled>Mover para…</option>
            {parentId !== null && <option value={ROOT}>(raiz)</option>}
            {folders
              .filter((f) => f.id !== parentId && !blocked.has(f.id))
              .map((f) => (
                <option key={f.id} value={f.id}>{"  ".repeat(f.depth)}{f.name}</option>
              ))}
          </select>
          {isFolder && (
            <button type="button" className={iconButton} onClick={() => setEditing(true)} aria-label={`Renomear ${node.name}`}>
              <Pencil className="size-4" aria-hidden />
            </button>
          )}
          <button type="button" className={iconButton} onClick={remove} aria-label={isFolder ? `Excluir pasta ${node.name}` : `Remover ${node.name} da collection`}>
            {isFolder ? <Trash2 className="size-4" aria-hidden /> : <Unlink className="size-4" aria-hidden />}
          </button>
        </div>
      </div>
      {confirming && (
        <div role="alertdialog" aria-label={`Excluir pasta ${node.name}`} className="my-1 flex flex-wrap items-center gap-3 rounded border border-danger/40 bg-danger/10 px-3 py-2 text-sm" style={{ marginLeft: `${depth * 1.25 + 0.5}rem` }}>
          <span>Excluir a pasta “{node.name}” e as subpastas?</span>
          <label className="flex items-center gap-1.5">
            <input type="checkbox" checked={deleteRequests} onChange={(e) => setDeleteRequests(e.target.checked)} />
            Excluir também os requests (senão eles ficam soltos)
          </label>
          <Button variant="danger" className="h-7" onClick={() => { setConfirming(false); actions.deleteFolder({ folderId: node.id, deleteRequests }); }}>Excluir</Button>
          <Button variant="ghost" className="h-7" onClick={() => setConfirming(false)}>Cancelar</Button>
        </div>
      )}
      {isFolder && (node.children?.length ?? 0) > 0 && (
        <ul role="group">
          <Nodes nodes={node.children ?? []} parentId={node.id} depth={depth + 1} folders={folders} actions={actions} dropTarget={dropTarget} dropProps={dropProps} />
        </ul>
      )}
    </li>
  );
}

function FolderSelect({ id, label, value, onChange, folders }: { id: string; label: string; value: string; onChange: (v: string) => void; folders: { id: string; name: string; depth: number }[] }) {
  return (
    <Field id={id} label={label}>
      <select id={id} value={value} onChange={(e) => onChange(e.target.value)} className="h-9 rounded-md border border-border bg-surface px-2 text-sm">
        <option value={ROOT}>(raiz)</option>
        {folders.map((f) => (
          <option key={f.id} value={f.id}>{"  ".repeat(f.depth)}{f.name}</option>
        ))}
      </select>
    </Field>
  );
}

function NewFolderForm({ folders, actions }: { folders: { id: string; name: string; depth: number }[]; actions: Actions }) {
  const [name, setName] = useState("");
  const [parent, setParent] = useState(ROOT);
  return (
    <Card className="p-4">
      <form
        aria-label="Nova pasta"
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          actions.createFolder({ name: name.trim(), parentFolderId: parent || null }, () => setName(""));
        }}
      >
        <div className="min-w-40 flex-1">
          <Field id="folder-name" label="Nova pasta">
            <Input id="folder-name" value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
          </Field>
        </div>
        <FolderSelect id="folder-parent" label="Dentro de" value={parent} onChange={setParent} folders={folders} />
        <Button type="submit" variant="secondary" disabled={!name.trim()}>
          <FolderPlus className="size-4" aria-hidden /> Criar pasta
        </Button>
      </form>
    </Card>
  );
}

function AddRequestForm({ folders, actions }: { folders: { id: string; name: string; depth: number }[]; actions: Actions }) {
  const requests = useUnassignedRequests();
  const [requestId, setRequestId] = useState("");
  const [folder, setFolder] = useState(ROOT);
  return (
    <Card className="p-4">
      <form
        aria-label="Adicionar request"
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          if (requestId) actions.place({ requestId, folderId: folder || null, position: null });
          setRequestId("");
        }}
      >
        <div className="min-w-40 flex-1">
          <Field id="place-request" label="Request salvo (sem collection)">
            <select id="place-request" value={requestId} onChange={(e) => setRequestId(e.target.value)} className="h-9 w-full rounded-md border border-border bg-surface px-2 text-sm" disabled={!requests.data?.length}>
              <option value="">{requests.isPending ? "Carregando…" : requests.data?.length ? "Escolha um request" : "Nenhum request solto"}</option>
              {requests.data?.map((r) => (
                <option key={r.id} value={r.id}>{r.method} {r.name}</option>
              ))}
            </select>
          </Field>
        </div>
        <FolderSelect id="place-folder" label="Na pasta" value={folder} onChange={setFolder} folders={folders} />
        <Button type="submit" variant="secondary" disabled={!requestId}>Adicionar</Button>
      </form>
      {requests.isError && <div className="mt-2"><ErrorBanner message={messageOf(requests.error)} /></div>}
    </Card>
  );
}
