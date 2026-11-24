import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { RequireAuth, SessionBoot } from "@/auth/auth";
import { AuthPage } from "@/auth/AuthPage";
import { features } from "@/features/registry";
import { WorkspaceScope } from "@/workspaces/workspace";
import { WorkspacesPage } from "@/workspaces/WorkspacesPage";
import { LandingPage } from "@/landing/LandingPage";
import { WorkspaceLayout } from "./Layout";

export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: { staleTime: 10_000, retry: (count, error) => count < 2 && !("status" in error && Number(error.status) < 500) },
    },
  });
}

/** All routes. Feature screens come from the registry; see src/features/README.md. */
export function AppRoutes() {
  const first = features[0]?.id ?? "";
  return (
    <Routes>
      <Route path="/login" element={<AuthPage mode="login" />} />
      <Route path="/register" element={<AuthPage mode="register" />} />
      <Route path="/" element={<LandingPage />} />
      <Route path="/app" element={<RequireAuth><WorkspacesPage /></RequireAuth>} />
      <Route
        path="/w/:token"
        element={
          <RequireAuth>
            <WorkspaceScope>
              <WorkspaceLayout />
            </WorkspaceScope>
          </RequireAuth>
        }
      >
        <Route index element={<Navigate to={first} replace />} />
        {features.map((feature) => (
          <Route key={feature.id} path={`${feature.id}/*`} element={<feature.component />} />
        ))}
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

export function App() {
  return (
    <QueryClientProvider client={createQueryClient()}>
      <BrowserRouter basename={import.meta.env.BASE_URL}>
        <SessionBoot>
          <AppRoutes />
        </SessionBoot>
      </BrowserRouter>
    </QueryClientProvider>
  );
}
