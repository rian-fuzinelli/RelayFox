import { apiUrl } from "@/api/base";
import type { components } from "@/api/schema";

export type AuthResponse = components["schemas"]["AuthResponse"];
export type User = components["schemas"]["UserResponse"];

/**
 * Session state. The access token lives only in memory; the refresh token is kept in localStorage so a reload
 * keeps you signed in. (Moving it to an httpOnly cookie would need API support; see web/README.md.)
 */
type Session = { accessToken: string; user: User } | null;

const refreshKey = "relayfox.refreshToken";
let session: Session = null;
let refreshing: Promise<boolean> | null = null;
const listeners = new Set<() => void>();

function emit() {
  for (const listener of listeners) listener();
}

function readStoredRefreshToken(): string | null {
  try {
    return localStorage.getItem(refreshKey);
  } catch {
    return null;
  }
}

function storeRefreshToken(token: string | null) {
  try {
    if (token) localStorage.setItem(refreshKey, token);
    else localStorage.removeItem(refreshKey);
  } catch {
    // Storage blocked (private mode): the session simply will not survive a reload.
  }
}

export const sessionStore = {
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
  getSnapshot: () => session,
  accessToken: () => session?.accessToken ?? null,
  hasStoredSession: () => readStoredRefreshToken() !== null,

  accept(response: AuthResponse) {
    session = { accessToken: response.accessToken, user: response.user };
    storeRefreshToken(response.refreshToken);
    emit();
  },

  clear() {
    session = null;
    storeRefreshToken(null);
    emit();
  },

  /** Exchanges the stored refresh token for a new pair. Concurrent callers share one request. */
  refresh(): Promise<boolean> {
    refreshing ??= (async () => {
      const refreshToken = readStoredRefreshToken();
      if (!refreshToken) return false;
      try {
        const response = await fetch(apiUrl("/api/auth/refresh"), {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ refreshToken }),
        });
        if (!response.ok) {
          sessionStore.clear();
          return false;
        }
        sessionStore.accept((await response.json()) as AuthResponse);
        return true;
      } catch {
        return false;
      } finally {
        refreshing = null;
      }
    })();
    return refreshing;
  },

  async logout() {
    const refreshToken = readStoredRefreshToken();
    sessionStore.clear();
    if (refreshToken) {
      await fetch(apiUrl("/api/auth/logout"), {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken }),
      }).catch(() => undefined);
    }
  },
};
