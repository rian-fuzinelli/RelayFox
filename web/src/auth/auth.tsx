import { useEffect, useState, useSyncExternalStore, type ReactNode } from "react";
import { Navigate, useLocation } from "react-router";
import { Spinner } from "@/ui";
import { apiUrl } from "@/api/base";
import { sessionStore, type AuthResponse } from "./session";

export function useSession() {
  return useSyncExternalStore(sessionStore.subscribe, sessionStore.getSnapshot);
}

/** Restores a stored session once on startup, before rendering protected routes. */
export function SessionBoot({ children }: { children: ReactNode }) {
  const [ready, setReady] = useState(() => !sessionStore.hasStoredSession() || sessionStore.getSnapshot() !== null);

  useEffect(() => {
    if (!ready) {
      void sessionStore.refresh().finally(() => setReady(true));
    }
  }, [ready]);

  return ready ? children : <div className="grid h-full place-items-center"><Spinner label="Restaurando sessão" /></div>;
}

export function RequireAuth({ children }: { children: ReactNode }) {
  const session = useSession();
  const location = useLocation();
  if (!session) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }

  return children;
}

export async function authenticate(path: "/api/auth/login" | "/api/auth/register", email: string, password: string) {
  const response = await fetch(apiUrl(path), {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ email, password }),
  });
  const body: unknown = await response.json().catch(() => ({}));
  if (!response.ok) {
    const problem = body as { detail?: string; title?: string; errors?: Record<string, string[]> };
    const fieldMessage = Object.values(problem.errors ?? {})[0]?.[0];
    throw new Error(problem.detail ?? fieldMessage ?? problem.title ?? "Não foi possível entrar.");
  }

  sessionStore.accept(body as AuthResponse);
}
