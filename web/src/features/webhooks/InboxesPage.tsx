import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import { fieldError, messageOf, unwrap } from "@/api/errors";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { CopyButton } from "./CopyButton";
import { captureUrl, formatDate } from "./format";

export function InboxesPage() {
  const { token } = useWorkspace();
  const queryClient = useQueryClient();
  const [ttl, setTtl] = useState("");

  const inboxes = useQuery({
    queryKey: ["webhooks", token, "inboxes"],
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/inboxes", { params: { path: { token } } })).items,
  });

  const create = useMutation({
    mutationFn: async (ttlMinutes: number | null) => {
      const created = unwrap(await api.POST("/api/inboxes", { body: { ttlMinutes } }));
      return unwrap(await api.PUT("/api/workspaces/{token}/inboxes/{inboxToken}", { params: { path: { token, inboxToken: created.token } } }));
    },
    onSuccess: async () => {
      setTtl("");
      await queryClient.invalidateQueries({ queryKey: ["webhooks", token, "inboxes"] });
    },
  });

  const unlink = useMutation({
    mutationFn: async (inboxToken: string) =>
      unwrap(await api.DELETE("/api/workspaces/{token}/inboxes/{inboxToken}", { params: { path: { token, inboxToken } } })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["webhooks", token, "inboxes"] }),
  });

  function submit(event: FormEvent) {
    event.preventDefault();
    create.mutate(ttl.trim() === "" ? null : Number(ttl));
  }

  const ttlError = fieldError(create.error, "ttlMinutes");

  return (
    <div className="p-8">
      <PageHeader title="Webhooks" description="Crie inboxes para capturar webhooks e inspecione cada evento em tempo real." />

      <Card className="mb-6">
        <form onSubmit={submit} className="flex flex-wrap items-end gap-3" aria-label="Nova inbox">
          <div className="w-56">
            <Field id="inbox-ttl" label="Validade em minutos (opcional)" error={ttlError}>
              <Input
                id="inbox-ttl"
                type="number"
                min={5}
                inputMode="numeric"
                placeholder="Padrão da API"
                value={ttl}
                onChange={(e) => setTtl(e.target.value)}
                aria-invalid={ttlError ? true : undefined}
                aria-describedby={ttlError ? "inbox-ttl-error" : undefined}
              />
            </Field>
          </div>
          <Button type="submit" busy={create.isPending}>
            Criar inbox
          </Button>
        </form>
        {create.isError && !ttlError && (
          <div className="mt-3">
            <ErrorBanner message={messageOf(create.error)} />
          </div>
        )}
      </Card>

      {unlink.isError && (
        <div className="mb-4">
          <ErrorBanner message={messageOf(unlink.error)} />
        </div>
      )}
      {inboxes.isPending && <Spinner />}
      {inboxes.isError && <ErrorBanner message={messageOf(inboxes.error)} />}
      {inboxes.data?.length === 0 && (
        <EmptyState title="Nenhuma inbox vinculada" description="Crie uma inbox para receber webhooks neste workspace." />
      )}
      {inboxes.data && inboxes.data.length > 0 && (
        <ul className="flex flex-col gap-3" aria-label="Inboxes vinculadas">
          {inboxes.data.map((inbox) => {
            const url = captureUrl(inbox.inboxToken);
            const expired = new Date(inbox.expiresAt).getTime() < Date.now();
            return (
              <li key={inbox.inboxId}>
                <Card className="flex flex-wrap items-center justify-between gap-3">
                  <div className="min-w-0 flex-1">
                    <code className="block truncate font-mono text-sm" title={url}>
                      {url}
                    </code>
                    <p className="mt-1 flex items-center gap-2 text-xs text-fg-muted">
                      {expired ? <Badge tone="danger">Expirada</Badge> : <Badge tone="success">Ativa</Badge>}
                      Expira em {formatDate(inbox.expiresAt)}
                    </p>
                  </div>
                  <div className="flex gap-2">
                    <CopyButton value={url} label={`Copiar URL de ${inbox.inboxToken}`} />
                    <Link
                      to={`inboxes/${inbox.inboxToken}`}
                      className="inline-flex h-9 items-center rounded-md bg-accent px-3.5 text-sm font-medium text-accent-fg hover:opacity-90"
                    >
                      Ver eventos
                    </Link>
                    <Button
                      variant="ghost"
                      busy={unlink.isPending && unlink.variables === inbox.inboxToken}
                      onClick={() => unlink.mutate(inbox.inboxToken)}
                      aria-label={`Desvincular ${inbox.inboxToken}`}
                    >
                      Desvincular
                    </Button>
                  </div>
                </Card>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
