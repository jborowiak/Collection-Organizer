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

/** The message of an {@link ApiError}, or a general one for anything else. */
export function errorMessage(error: unknown): string {
  return error instanceof ApiError ? error.message : 'Something went wrong. Please try again.';
}
