/** Values put into a text, e.g. `{{name}}`; a numeric `count` also chooses the plural form. */
export type Params = Readonly<Record<string, string | number>>;

/**
 * A text to show, translated when it is shown (so it follows a change of language): a key of the
 * translation files, or a text that is shown as it is (e.g. the API's own message), or both: the
 * key when it is known, otherwise the text.
 */
export interface Message {
  readonly key?: string;
  readonly params?: Params;
  readonly text?: string;
}

/** A text from the translation files. */
export function say(key: string, params?: Params): Message {
  return params ? { key, params } : { key };
}

/** A text that is shown as it is. */
export function literal(text: string): Message {
  return { text };
}
