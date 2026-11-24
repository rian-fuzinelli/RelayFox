import createClient from "openapi-fetch";
import { API_BASE } from "./base";
import { sessionStore } from "@/auth/session";
import type { paths } from "./schema";

/**
 * fetch with the access token attached. On a 401 it refreshes the session once and retries the request,
 * so feature code never deals with token expiry.
 */
export async function authFetch(input: Request): Promise<Response> {
  const retry = input.clone();
  const response = await fetch(withToken(input));
  if (response.status !== 401 || !sessionStore.hasStoredSession()) {
    return response;
  }

  return (await sessionStore.refresh()) ? fetch(withToken(retry)) : response;
}

function withToken(request: Request): Request {
  const token = sessionStore.accessToken();
  if (token) {
    request.headers.set("Authorization", `Bearer ${token}`);
  }

  return request;
}

/** Typed client for the RelayFox API. Paths, params and bodies come from the generated OpenAPI schema. */
export const api = createClient<paths>({ baseUrl: API_BASE || (globalThis.location?.origin ?? ""), fetch: authFetch });

export type Schemas = import("./schema").components["schemas"];
