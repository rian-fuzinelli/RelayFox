/** A failed API call, carrying the ProblemDetails the API returns (code, detail, field errors). */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string | undefined,
    message: string,
    readonly fieldErrors: Record<string, string[]> = {},
  ) {
    super(message);
    this.name = "ApiError";
  }
}

type Problem = { title?: string | null; detail?: string | null; code?: string; errors?: Record<string, string[]> };

/**
 * Unwraps an openapi-fetch result: returns data or throws an ApiError.
 * Use it inside React Query functions so failures land in `error`.
 */
export function unwrap<T>(result: { data?: T; error?: unknown; response: Response }): T {
  if (result.response.ok) {
    return result.data as T;
  }

  const problem = (result.error ?? {}) as Problem;
  const fieldErrors = problem.errors ?? {};
  const firstFieldError = Object.values(fieldErrors)[0]?.[0];
  const message = problem.detail ?? firstFieldError ?? problem.title ?? `A API respondeu ${result.response.status}.`;
  throw new ApiError(result.response.status, problem.code, message, fieldErrors);
}

/** Human-readable message for any error thrown by a query or mutation. */
export function messageOf(error: unknown): string {
  if (error instanceof ApiError) return error.message;
  if (error instanceof Error) return error.message;
  return "Algo deu errado.";
}

/** The error for one field (case-insensitive, as ASP.NET names fields in PascalCase). */
export function fieldError(error: unknown, field: string): string | undefined {
  if (!(error instanceof ApiError)) return undefined;
  const entry = Object.entries(error.fieldErrors).find(([key]) => key.toLowerCase() === field.toLowerCase());
  return entry?.[1][0];
}
