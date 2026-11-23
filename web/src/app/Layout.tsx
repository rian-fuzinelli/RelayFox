import { LogOut } from "lucide-react";
import { Link, NavLink, Outlet, useNavigate } from "react-router";
import { sessionStore } from "@/auth/session";
import { useSession } from "@/auth/auth";
import { features } from "@/features/registry";
import { cn } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";

export function WorkspaceLayout() {
  const { token } = useWorkspace();
  const session = useSession();
  const navigate = useNavigate();

  async function logout() {
    await sessionStore.logout();
    void navigate("/login", { replace: true });
  }

  return (
    <div className="flex h-full">
      <aside className="flex w-56 shrink-0 flex-col border-r border-border bg-surface">
        <Link to="/app" className="flex items-center gap-2 px-4 py-4 font-semibold">
          <span aria-hidden>🦊</span> RelayFox
        </Link>
        <p className="px-4 pb-3 font-mono text-xs text-fg-muted" title={token}>
          {token.slice(0, 10)}…
        </p>
        <nav aria-label="Seções do workspace" className="flex flex-1 flex-col gap-0.5 px-2">
          {features.map((feature) => (
            <NavLink
              key={feature.id}
              to={`/w/${token}/${feature.id}`}
              className={({ isActive }) =>
                cn(
                  "flex items-center gap-2.5 rounded-md px-2.5 py-1.5 text-sm text-fg-muted hover:bg-surface-muted hover:text-fg",
                  isActive && "bg-surface-muted font-medium text-fg",
                )
              }
            >
              <feature.icon className="size-4" aria-hidden />
              {feature.label}
            </NavLink>
          ))}
        </nav>
        <div className="border-t border-border p-3">
          <p className="truncate text-xs text-fg-muted" title={session?.user.email}>
            {session?.user.email}
          </p>
          <button type="button" onClick={() => void logout()} className="mt-2 flex items-center gap-2 text-sm text-fg-muted hover:text-fg">
            <LogOut className="size-4" aria-hidden /> Sair
          </button>
        </div>
      </aside>
      <main className="min-w-0 flex-1 overflow-auto">
        <Outlet />
      </main>
    </div>
  );
}
