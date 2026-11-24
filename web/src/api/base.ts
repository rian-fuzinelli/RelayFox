/**
 * Origin of the RelayFox API. Empty (the default) means same origin: the dev proxy or a reverse proxy
 * forwards /api, /hubs, /in and /mock. Set VITE_API_URL at build time when the web is hosted apart
 * from the API (e.g. GitHub Pages).
 */
export const API_BASE = (import.meta.env.VITE_API_URL ?? "").replace(/\/+$/, "");

/** Absolute URL for an API path such as "/api/auth/login". */
export function apiUrl(path: string): string {
  return `${API_BASE}${path}`;
}
