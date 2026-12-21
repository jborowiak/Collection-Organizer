import { EnvironmentProviders, inject, Injectable, isDevMode, signal } from '@angular/core';
import { provideTransloco, Translation, TranslocoLoader, TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { formatDate, formatNumber, formatPercent } from '../format';
import { chooseLanguage, DEFAULT_LANGUAGE, Language, LANGUAGE_KEY, LANGUAGES } from './language';
import { Message, Params } from './message';

/**
 * The translation files are part of the build (a chunk each, loaded when first needed), so they get
 * hashed names, are kept by the service worker like the rest of the app, and need no request of
 * their own.
 */
class BundledLoader implements TranslocoLoader {
  getTranslation(language: string): Promise<Translation> {
    return (language === 'pl' ? import('./pl.json') : import('./en.json')).then((m) => m.default);
  }
}

export function provideI18n(): EnvironmentProviders[] {
  return provideTransloco({
    config: {
      availableLangs: [...LANGUAGES],
      defaultLang: DEFAULT_LANGUAGE,
      reRenderOnLangChange: true,
      prodMode: !isDevMode(),
      // Every key is in both files (translations.spec.ts); a missing one shows as its key.
      missingHandler: { logMissingKey: isDevMode(), useFallbackTranslation: false },
    },
    loader: BundledLoader,
  });
}

/** The interface language and its texts (architecture §4.1, "Languages"). */
@Injectable({ providedIn: 'root' })
export class I18n {
  private readonly transloco = inject(TranslocoService);
  private readonly current = signal<Language>(DEFAULT_LANGUAGE);

  /** The language shown; changes only once its texts are loaded. */
  readonly language = this.current.asReadonly();

  /** Loads the language to start with, before the first page is drawn. */
  async start(): Promise<void> {
    await this.show(chooseLanguage(readSaved(), navigator.languages ?? [navigator.language]));
  }

  /** Switches the language at once and remembers the choice. */
  async use(language: Language): Promise<void> {
    try {
      localStorage.setItem(LANGUAGE_KEY, language);
    } catch {
      // Storage can be blocked; the choice then lasts until the page is closed.
    }
    await this.show(language);
  }

  /**
   * The text of a key or message in the current language. With a numeric `count`, the key names a
   * group of plural forms (`one`, `few`, `many`, `other`) and the form is chosen for the count.
   * Reading it in a template or `computed` follows a change of language.
   */
  t(keyOrMessage: string | Message, params?: Params): string {
    const language = this.current();
    const message = typeof keyOrMessage === 'string' ? { key: keyOrMessage, params } : keyOrMessage;
    const values = { ...message.params, ...params };
    const key = message.key;
    if (key === undefined || (message.text !== undefined && !this.has(key, language))) {
      return message.text ?? '';
    }
    const count = values['count'];
    if (typeof count === 'number' && this.has(`${key}.other`, language)) {
      const form = new Intl.PluralRules(language).select(count);
      const shown = { ...values, count: formatNumber(count, language) };
      const formKey = this.has(`${key}.${form}`, language) ? `${key}.${form}` : `${key}.other`;
      return this.transloco.translate(formKey, shown, language);
    }
    return this.transloco.translate(key, values, language);
  }

  /** A whole number with thousands separators, in the current language. */
  number(value: number): string {
    return formatNumber(value, this.current());
  }

  /** A share (0..1) as a whole percentage, in the current language. */
  percent(share: number): string {
    return formatPercent(share, this.current());
  }

  /** A date without the time, in the current language's short format. */
  date(iso: string): string {
    return formatDate(iso, this.current());
  }

  /** Whether the key has a text, or a group of plural forms, in the language. */
  private has(key: string, language: Language): boolean {
    const translation = this.transloco.getTranslation(language);
    return key in translation || `${key}.other` in translation;
  }

  private async show(language: Language): Promise<void> {
    await firstValueFrom(this.transloco.load(language));
    this.transloco.setActiveLang(language);
    this.current.set(language);
    document.documentElement.lang = language;
  }
}

function readSaved(): string | null {
  try {
    return localStorage.getItem(LANGUAGE_KEY);
  } catch {
    return null;
  }
}
