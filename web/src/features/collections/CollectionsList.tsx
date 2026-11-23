import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import { fieldError, messageOf, unwrap } from "@/api/errors";
import { Button, Card, EmptyState, ErrorBanner, Field, Input, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { formatDate, useCollections, useCollectionsMutation } from "./api";

export function CollectionsList() {
  const { token } = useWorkspace();
  const collections = useCollections();
  const [name, setName] = useState("");
  const create = useCollectionsMutation(async (t, body: { name: string }) =>
    unwrap(await api.POST("/api/workspaces/{token}/collections", { params: { path: { token: t } }, body })),
  );

  function submit(event: FormEvent) {
    event.preventDefault();
    create.mutate({ name: name.trim() }, { onSuccess: () => setName("") });
  }

  return (
    <div className="p-8">
      <PageHeader title="Collections" description="Organize requests salvos em pastas e rode todos em sequência." />
      <Card className="mb-6">
        <form onSubmit={submit} className="flex flex-wrap items-end gap-3" aria-label="Nova collection">
          <div className="min-w-64 flex-1">
            <Field id="new-collection-name" label="Nome da nova collection" error={fieldError(create.error, "name")}>
              <Input id="new-collection-name" value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
            </Field>
          </div>
          <Button type="submit" busy={create.isPending} disabled={!name.trim()}>
            Criar collection
          </Button>
        </form>
        {create.isError && !fieldError(create.error, "name") && <div className="mt-3"><ErrorBanner message={messageOf(create.error)} /></div>}
      </Card>

      {collections.isPending && <Spinner />}
      {collections.isError && <ErrorBanner message={messageOf(collections.error)} />}
      {collections.data?.length === 0 && <EmptyState title="Nenhuma collection ainda" description="Crie a primeira collection acima." />}
      {collections.data && collections.data.length > 0 && (
        <ul className="divide-y divide-border rounded-lg border border-border bg-surface">
          {collections.data.map((item) => (
            <li key={item.id}>
              <Link to={`/w/${token}/collections/${item.id}`} className="flex items-center justify-between gap-4 px-4 py-3 hover:bg-surface-muted">
                <span className="font-medium">{item.name}</span>
                <span className="text-sm text-fg-muted">
                  {item.folderCount} pastas · {item.requestCount} requests · {formatDate(item.updatedAt)}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
