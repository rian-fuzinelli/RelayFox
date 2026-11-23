import { http, HttpResponse } from "msw";
import { setupServer } from "msw/node";
import type { AuthResponse } from "@/auth/session";
import { sessionStore } from "@/auth/session";

/** Mock API for component tests. Add per-test handlers with `server.use(...)`. Unhandled requests fail the test. */
export const server = setupServer();

export { http, HttpResponse };

export const testUser = { id: "0190a1b2-0000-7000-8000-000000000001", email: "dev@relayfox.test", createdAt: "2026-11-23T00:00:00Z" };

export function authResponse(accessToken = "access-1", refreshToken = "refresh-1"): AuthResponse {
  return {
    accessToken,
    accessTokenExpiresAt: "2026-11-23T00:15:00Z",
    refreshToken,
    refreshTokenExpiresAt: "2026-12-23T00:00:00Z",
    user: testUser,
  };
}

/** Starts the test signed in (as if the user had logged in). */
export function signIn(accessToken = "access-1") {
  sessionStore.accept(authResponse(accessToken));
}

export const workspaceToken = "ws_tokenAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

export const myWorkspaces = http.get("*/api/workspaces", () =>
  HttpResponse.json({ items: [{ token: workspaceToken, role: "owner", createdAt: "2026-11-01T00:00:00Z", joinedAt: "2026-11-01T00:00:00Z" }] }),
);
