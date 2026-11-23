import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { useNavigate } from "react-router";
import { api } from "@/api/client";
import { messageOf, unwrap } from "@/api/errors";
import { Button, Card, ErrorBanner, Field, Input } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";

const CONFIRM_WORD = "apagar";

export function DangerZone() {
  const { token, role } = useWorkspace();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [confirming, setConfirming] = useState(false);
  const [typed, setTyped] = useState("");

  const remove = useMutation({
    mutationFn: async () => unwrap(await api.DELETE("/api/workspaces/{token}", { params: { path: { token } } })),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["workspaces"] });
      void navigate("/app", { replace: true });
    },
  });

  if (role !== "owner") return null;

  function submit(event: FormEvent) {
    event.preventDefault();
    if (typed.trim().toLowerCase() === CONFIRM_WORD) remove.mutate();
  }

  return (
    <section aria-labelledby="danger-title">
      <h2 id="danger-title" className="mb-3 text-base font-semibold text-danger">
        Zona de perigo
      </h2>
      <Card className="flex flex-col gap-3 border-danger/40">
        <p className="text-sm">Apagar o workspace remove requests, coleções, mocks, histórico e vínculos de inbox. Não dá para desfazer.</p>
        {!confirming ? (
          <div>
            <Button variant="danger" onClick={() => setConfirming(true)}>
              Apagar workspace
            </Button>
          </div>
        ) : (
          <form onSubmit={submit} className="flex flex-wrap items-end gap-3" aria-label="Confirmar exclusão do workspace">
            <div className="min-w-64 flex-1">
              <Field id="confirm-delete" label={`Digite “${CONFIRM_WORD}” para confirmar`}>
                <Input id="confirm-delete" autoFocus autoComplete="off" value={typed} onChange={(e) => setTyped(e.target.value)} />
              </Field>
            </div>
            <Button type="submit" variant="danger" disabled={typed.trim().toLowerCase() !== CONFIRM_WORD} busy={remove.isPending}>
              Apagar definitivamente
            </Button>
            <Button
              variant="ghost"
              onClick={() => {
                setConfirming(false);
                setTyped("");
              }}
            >
              Cancelar
            </Button>
          </form>
        )}
        {remove.isError && <ErrorBanner message={messageOf(remove.error)} />}
      </Card>
    </section>
  );
}
