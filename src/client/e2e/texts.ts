import { test as base } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

/**
 * Expected texts come from the app's own translation files (docs/06-polish-language-plan.md, L6),
 * so the same tests run in English and in Polish.
 */
type Language = 'en' | 'pl';
type Texts = { [key: string]: string | Texts };
type Params = Record<string, string | number>;

const client = join(__dirname, '..');

function load(language: Language): Texts {
  return JSON.parse(readFileSync(join(client, 'src/app/i18n', `${language}.json`), 'utf8')) as Texts;
}

const files: Record<Language, Texts> = { en: load('en'), pl: load('pl') };

function find(language: Language, key: string): string | Texts {
  let value: string | Texts | undefined = files[language];
  for (const part of key.split('.')) {
    value = typeof value === 'object' ? value[part] : undefined;
  }
  if (value === undefined) {
    throw new Error(`No text "${key}" in ${language}.json`);
  }
  return value;
}

function fill(text: string, params: Params): string {
  return text.replace(/\{\{\s*(\w+)\s*\}\}/g, (_, name: string) => String(params[name] ?? ''));
}

const escape = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** The language a browser locale such as 'pl-PL' picks in the app (en for anything else). */
export function languageOf(locale: string | undefined): Language {
  return locale?.toLowerCase().startsWith('pl') ? 'pl' : 'en';
}

export class Text {
  constructor(readonly language: Language) {}

  /** The text of a key with its values filled in. */
  of(key: string, params: Params = {}): string {
    const value = find(this.language, key);
    if (typeof value !== 'string') {
      throw new Error(`"${key}" is a group of forms; use pattern()`);
    }
    return fill(value, params);
  }

  /** Matches the text of any of these keys with any values, or any of their plural forms. */
  pattern(...keys: string[]): RegExp {
    const forms = keys.flatMap((key) => {
      const value = find(this.language, key);
      return typeof value === 'string' ? [value] : Object.values(value).map(String);
    });
    return new RegExp(forms.map((f) => f.split(/\{\{\s*\w+\s*\}\}/).map(escape).join('.*')).join('|'));
  }

  /** A country's name as the app shows it. */
  country(code: string): string {
    return new Intl.DisplayNames([this.language], { type: 'region' }).of(code) ?? code;
  }
}

/** The landing page texts: English from index.html, Polish from js/landing-pl.js. */
export function landingTexts(language: Language): Record<string, string> {
  const texts: Record<string, string> = {};
  if (language === 'en') {
    const html = readFileSync(join(client, 'src/index.html'), 'utf8');
    for (const match of html.matchAll(/data-i18n="(\w+)"[^>]*>([^<]*)</g)) {
      texts[match[1]] = match[2];
    }
  } else {
    const script = readFileSync(join(client, 'public/js/landing-pl.js'), 'utf8');
    for (const match of script.matchAll(/^\s+(\w+): '([^']*)',?$/gm)) {
      texts[match[1]] = match[2];
    }
  }
  return texts;
}

/** Every key index.html asks for with data-i18n, data-i18n-html, data-i18n-aria or data-i18n-content. */
export function landingKeys(): string[] {
  const html = readFileSync(join(client, 'src/index.html'), 'utf8');
  return [...new Set([...html.matchAll(/data-i18n(?:-html|-aria|-content)?="(\w+)"/g)].map((m) => m[1]))];
}

/** Playwright's test with `text`: the expected texts in the language of the project's locale. */
export const test = base.extend<{ text: Text }>({
  text: async ({ locale }, use) => {
    await use(new Text(languageOf(locale)));
  },
});

export { expect } from '@playwright/test';
