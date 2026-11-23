import { useState, type FormEvent } from "react";
import { Link, Navigate, useLocation, useNavigate } from "react-router";
import { Button, Card, ErrorBanner, Field, Input } from "@/ui";
import { authenticate, useSession } from "./auth";

type Mode = "login" | "register";

const copy: Record<Mode, { title: string; submit: string; switchText: string; switchLink: string; switchTo: string }> = {
  login: { title: "Entrar no RelayFox", submit: "Entrar", switchText: "Ainda não tem conta?", switchLink: "Criar conta", switchTo: "/register" },
  register: { title: "Criar conta", submit: "Criar conta", switchText: "Já tem conta?", switchLink: "Entrar", switchTo: "/login" },
};

export function AuthPage({ mode }: { mode: Mode }) {
  const session = useSession();
  const navigate = useNavigate();
  const location = useLocation();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const text = copy[mode];
  const destination = (location.state as { from?: string } | null)?.from ?? "/app";

  if (session) {
    return <Navigate to={destination} replace />;
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await authenticate(mode === "login" ? "/api/auth/login" : "/api/auth/register", email, password);
      void navigate(destination, { replace: true });
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "Algo deu errado.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <main className="grid min-h-full place-items-center p-6">
      <Card className="w-full max-w-sm">
        <div className="mb-6 flex items-center gap-2">
          <span aria-hidden className="text-2xl">🦊</span>
          <h1 className="text-lg font-semibold">{text.title}</h1>
        </div>
        <form className="flex flex-col gap-4" onSubmit={submit} noValidate>
          {error && <ErrorBanner message={error} />}
          <Field id="email" label="E-mail">
            <Input id="email" type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
          </Field>
          <Field id="password" label="Senha">
            <Input
              id="password"
              type="password"
              autoComplete={mode === "login" ? "current-password" : "new-password"}
              minLength={10}
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </Field>
          {mode === "register" && <p className="-mt-2 text-xs text-fg-muted">Mínimo de 10 caracteres.</p>}
          <Button type="submit" busy={busy} className="mt-2">
            {text.submit}
          </Button>
        </form>
        <p className="mt-6 text-center text-sm text-fg-muted">
          {text.switchText}{" "}
          <Link to={text.switchTo} state={location.state} className="font-medium text-accent hover:underline">
            {text.switchLink}
          </Link>
        </p>
      </Card>
    </main>
  );
}
