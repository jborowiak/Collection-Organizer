import { Message, Params } from '../i18n/message';

/** The API's code for one of its messages, with the values in it (architecture §7). */
export interface ErrorCode {
  code?: string | null;
  values?: Params | null;
}

/** The API's English text, translated by its code when the translation files know it (`errors.<code>`). */
export function coded(text: string, code: ErrorCode | null | undefined): Message {
  return code?.code ? { key: `errors.${code.code}`, params: code.values ?? undefined, text } : { text };
}

/** The API could not be reached or refused the request. The message can be shown to the user. */
export class ApiError extends Error {
  /**
   * @param detail What to tell the user.
   * @param status Null when no answer came at all.
   * @param errors Validation errors per field, named as in the API (e.g. "name"), in the API's words; empty otherwise.
   * @param codes The codes of `errors`, in the same order.
   */
  constructor(
    readonly detail: Message,
    readonly status: number | null = null,
    readonly errors: Readonly<Record<string, string[]>> = {},
    readonly codes: Readonly<Record<string, ErrorCode[]>> = {},
  ) {
    super(detail.text ?? detail.key);
    this.name = 'ApiError';
  }

  /** The field errors, ready to show. */
  fieldErrors(): Readonly<Record<string, Message[]>> {
    return Object.fromEntries(
      Object.entries(this.errors).map(([field, texts]) => [field, texts.map((text, i) => coded(text, this.codes[field]?.[i]))]),
    );
  }
}

/**
 * The message of an {@link ApiError}. Anything else is unexpected and is thrown again, so that it
 * reaches the page's error handler (as Blazor pages caught only ApiException).
 */
export function apiMessage(e: unknown): Message {
  if (e instanceof ApiError) {
    return e.detail;
  }
  throw e;
}

/** The first field error of an API error, e.g. "Another person has this name."; null if none. */
export function firstFieldError(e: unknown): Message | null {
  return e instanceof ApiError ? (Object.values(e.fieldErrors())[0]?.[0] ?? null) : null;
}
