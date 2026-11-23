import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { useNavigate } from "react-router";
import { api } from "@/api/client";
import { fieldError, messageOf, unwrap } from "@/api/errors";
import { useSession } from "@/auth/auth";
import { Badge, Button, Card, EmptyState, ErrorBanner, Field, Input, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";

export function MembersSection() {
  const { token, role } = useWorkspace();
  const isOwner = role === "owner";
  const me = useSession()?.user.id;
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [email, setEmail] = useState("");
  const membersKey = ["settings", token, "members"];

  const members = useQuery({
    queryKey: membersKey,
    queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/members", { params: { path: { token } } })).items,
  });

  const invite = useMutation({
    mutationFn: async () => unwrap(await api.POST("/api/workspaces/{token}/members", { params: { path: { token } }, body: { email: email.trim() } })),
    onSuccess: async () => {
      setEmail("");
      await queryClient.invalidateQueries({ queryKey: membersKey });
    },
  });

  const remove = useMutation({
    mutationFn: async (userId: string) =>
      unwrap(await api.DELETE("/api/workspaces/{token}/members/{userId}", { params: { path: { token, userId } } })),
    onSuccess: async (_data, userId) => {
      if (userId === me) {
        await queryClient.invalidateQueries({ queryKey: ["workspaces"] });
        void navigate("/app", { replace: true });
        return;
      }
      await queryClient.invalidateQueries({ queryKey: membersKey });
    },
  });

  function submit(event: FormEvent) {
    event.preventDefault();
    invite.mutate();
  }

  const emailError = fieldError(invite.error, "email");

  return (
    <section aria-labelledby="members-title">
      <h2 id="members-title" className="mb-3 text-base font-semibold">
        Membros
      </h2>
      <Card className="flex flex-col gap-4">
        {isOwner && (
          <form onSubmit={submit} className="flex flex-wrap items-end gap-3" aria-label="Convidar membro">
            <div className="min-w-64 flex-1">
              <Field id="invite-email" label="E-mail de um usuário do RelayFox" error={emailError}>
                <Input
                  id="invite-email"
                  type="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  aria-invalid={emailError ? true : undefined}
                  aria-describedby={emailError ? "invite-email-error" : undefined}
                />
              </Field>
            </div>
            <Button type="submit" busy={invite.isPending}>
              Convidar
            </Button>
          </form>
        )}
        {invite.isError && !emailError && <ErrorBanner message={messageOf(invite.error)} />}
        {remove.isError && <ErrorBanner message={messageOf(remove.error)} />}

        {members.isPending && <Spinner />}
        {members.isError && <ErrorBanner message={messageOf(members.error)} />}
        {members.data?.length === 0 && <EmptyState title="Nenhum membro" />}
        {members.data && members.data.length > 0 && (
          <ul className="flex flex-col divide-y divide-border" aria-label="Membros">
            {members.data.map((member) => {
              const self = member.userId === me;
              const memberIsOwner = member.role === "owner";
              return (
                <li key={member.userId} className="flex items-center justify-between gap-3 py-2">
                  <span className="flex min-w-0 items-center gap-2 text-sm">
                    <span className="truncate">{member.email}</span>
                    {self && <span className="text-fg-muted">(você)</span>}
                    <Badge tone={memberIsOwner ? "accent" : "neutral"}>{memberIsOwner ? "Dono" : "Membro"}</Badge>
                  </span>
                  {!memberIsOwner && self && (
                    <Button variant="secondary" busy={remove.isPending && remove.variables === member.userId} onClick={() => remove.mutate(member.userId)}>
                      Sair do workspace
                    </Button>
                  )}
                  {!memberIsOwner && !self && isOwner && (
                    <Button
                      variant="ghost"
                      aria-label={`Remover ${member.email}`}
                      busy={remove.isPending && remove.variables === member.userId}
                      onClick={() => remove.mutate(member.userId)}
                    >
                      Remover
                    </Button>
                  )}
                </li>
              );
            })}
          </ul>
        )}
      </Card>
    </section>
  );
}
