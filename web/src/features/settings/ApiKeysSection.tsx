import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Check, Copy, TriangleAlert } from "lucide-react";
import { useState, type FormEvent } from "react";
import { api } from "@/api/client";
import { ApiError, fieldError, messageOf, unwrap } from "@/api/errors";
import type { components } from "@/api/schema";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";

type CreatedKey = components["schemas"]["CreatedApiKeyResponse"];

const formatDate = (iso: string) => new Date(iso).toLocaleString("pt-BR");

export function ApiKeysSection() {
  const { token, role } = useWorkspace();
  const isOwner = role === "owner";
  const queryClient = useQueryClient();
  const [name, setName] = useState("");
  const [created, setCreated] = useState<CreatedKey | null>(null);
  const [copied, setCopied] = useState(false);
  const keysKey = ["settings", token, "api-keys"];

  // Listing keys is owner-only in the API, so members do not even ask.
  const keys = useQuery({
    queryKey: keysKey,
    enabled: isOwner,
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/api-keys", { params: { path: { token } } })).items,
  });

  const create = useMutation({
    mutationFn: async () => unwrap(await api.POST("/api/workspaces/{token}/api-keys", { params: { path: { token } }, body: { name: name.trim() } })),
    onSuccess: async (key) => {
      setName("");
      setCopied(false);
      setCreated(key);
      await queryClient.invalidateQueries({ queryKey: keysKey });
    },
  });

  const revoke = useMutation({
    mutationFn: async (keyId: string) => unwrap(await api.DELETE("/api/workspaces/{token}/api-keys/{keyId}", { params: { path: { token, keyId } } })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keysKey }),
  });

  function submit(event: FormEvent) {
    event.preventDefault();
    create.mutate();
  }

  const nameError = fieldError(create.error, "name");
  const forbidden = [keys.error, create.error, revoke.error].some((e) => e instanceof ApiError && e.status === 403);

  return (
    <section aria-labelledby="keys-title">
      <h2 id="keys-title" className="mb-3 text-base font-semibold">
        Chaves de API
      </h2>
      <Card className="flex flex-col gap-4">
        <p className="text-sm text-fg-muted">
          Uma chave dá acesso de membro a este workspace, sem login. Envie no header <code className="font-mono">X-Api-Key</code>.
        </p>

        {!isOwner || forbidden ? (
          <p role="note" className="text-sm text-fg-muted">
            Só o dono do workspace pode criar, ver e revogar chaves de API.
          </p>
        ) : (
          <>
            <form onSubmit={submit} className="flex flex-wrap items-end gap-3" aria-label="Nova chave de API">
              <div className="min-w-64 flex-1">
                <Field id="key-name" label="Nome da chave" error={nameError}>
                  <Input
                    id="key-name"
                    required
                    maxLength={100}
                    placeholder="CI, script local…"
                    value={name}
                    onChange={(e) => setName(e.target.value)}
                    aria-invalid={nameError ? true : undefined}
                    aria-describedby={nameError ? "key-name-error" : undefined}
                  />
                </Field>
              </div>
              <Button type="submit" busy={create.isPending}>
                Criar chave
              </Button>
            </form>
            {create.isError && !nameError && <ErrorBanner message={messageOf(create.error)} />}

            {created && (
              <div role="alert" className="flex flex-col gap-2 rounded-md border border-warning/50 bg-warning/10 p-3 text-sm">
                <p className="flex items-center gap-2 font-medium">
                  <TriangleAlert className="size-4 text-warning" aria-hidden />
                  Copie a chave “{created.name}” agora. Ela não será mostrada de novo.
                </p>
                <div className="flex flex-wrap items-center gap-2">
                  <code className="min-w-0 flex-1 break-all rounded bg-surface px-2 py-1.5 font-mono text-xs" data-testid="new-api-key">
                    {created.key}
                  </code>
                  <Button
                    variant="secondary"
                    onClick={async () => {
                      await navigator.clipboard.writeText(created.key);
                      setCopied(true);
                    }}
                  >
                    {copied ? <Check className="size-4" aria-hidden /> : <Copy className="size-4" aria-hidden />}
                    {copied ? "Copiada" : "Copiar chave"}
                  </Button>
                  <Button variant="ghost" onClick={() => setCreated(null)}>
                    Já guardei
                  </Button>
                </div>
              </div>
            )}

            {revoke.isError && <ErrorBanner message={messageOf(revoke.error)} />}
            {keys.isPending && <Spinner />}
            {keys.isError && <ErrorBanner message={messageOf(keys.error)} />}
            {keys.data?.length === 0 && <EmptyState title="Nenhuma chave" description="Crie uma chave para usar a API em scripts e na CI." />}
            {keys.data && keys.data.length > 0 && (
              <table className="w-full text-left text-sm">
                <caption className="sr-only">Chaves de API</caption>
                <thead className="text-xs text-fg-muted">
                  <tr>
                    <th scope="col" className="pb-2 font-medium">Nome</th>
                    <th scope="col" className="pb-2 font-medium">Prefixo</th>
                    <th scope="col" className="pb-2 font-medium">Último uso</th>
                    <th scope="col" className="pb-2 font-medium"><span className="sr-only">Ações</span></th>
                  </tr>
                </thead>
                <tbody>
                  {keys.data.map((key) => (
                    <tr key={key.id} className="border-t border-border">
                      <td className="py-2">{key.name}</td>
                      <td className="py-2 font-mono text-xs">{key.prefix}…</td>
                      <td className="py-2 text-fg-muted">{key.lastUsedAt ? formatDate(key.lastUsedAt) : "Nunca"}</td>
                      <td className="py-2 text-right">
                        {key.revokedAt ? (
                          <Badge tone="danger">Revogada</Badge>
                        ) : (
                          <Button
                            variant="ghost"
                            aria-label={`Revogar ${key.name}`}
                            busy={revoke.isPending && revoke.variables === key.id}
                            onClick={() => revoke.mutate(key.id)}
                          >
                            Revogar
                          </Button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </>
        )}
      </Card>
    </section>
  );
}
