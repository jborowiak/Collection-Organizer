// Which language the interface uses (architecture §4.1, "Languages"). js/boot.js repeats this rule
// for the landing page, so both always agree.

export const LANGUAGES = ['en', 'pl'] as const;
export type Language = (typeof LANGUAGES)[number];

export const DEFAULT_LANGUAGE: Language = 'en';

/** Where the user's own choice is kept; js/boot.js reads the same key. */
export const LANGUAGE_KEY = 'language';

export function isLanguage(value: unknown): value is Language {
  return typeof value === 'string' && (LANGUAGES as readonly string[]).includes(value);
}

/**
 * The saved choice; otherwise the first of the browser's languages that the app has ("pl-PL" counts
 * as "pl"); otherwise English.
 */
export function chooseLanguage(saved: string | null, preferred: readonly string[]): Language {
  if (isLanguage(saved)) {
    return saved;
  }
  for (const tag of preferred) {
    const language = tag.toLowerCase().split('-')[0];
    if (isLanguage(language)) {
      return language;
    }
  }
  return DEFAULT_LANGUAGE;
}
