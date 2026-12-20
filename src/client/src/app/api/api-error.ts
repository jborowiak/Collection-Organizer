/** The API could not be reached or refused the request. The message can be shown to the user. */
export class ApiError extends Error {
  /**
   * @param status Null when no answer came at all.
   * @param errors Validation errors per field, named as in the API (e.g. "name"); empty otherwise.
   */
  constructor(
    message: string,
    readonly status: number | null = null,
    readonly errors: Readonly<Record<string, string[]>> = {},
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

/**
 * The message of an {@link ApiError}. Anything else is unexpected and is thrown again, so that it
 * reaches the page's error handler (as Blazor pages caught only ApiException).
 */
export function apiMessage(e: unknown): string {
  if (e instanceof ApiError) {
    return e.message;
  }
  throw e;
}

/** The first field error of an API error, e.g. "Another person has this name."; null if none. */
export function firstFieldError(e: unknown): string | null {
  return e instanceof ApiError ? (Object.values(e.errors)[0]?.[0] ?? null) : null;
}
