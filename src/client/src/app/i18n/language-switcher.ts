import { Component, inject } from '@angular/core';
import { I18n } from './i18n';
import { Language, LANGUAGES } from './language';

/** Names of the languages in themselves, so that each can be found whatever is shown. */
const NAMES: Record<Language, string> = { en: 'English', pl: 'Polski' };

/** EN | PL in the app bar; the chosen language is remembered (FR-60). */
@Component({
  selector: 'app-language-switcher',
  template: `
    <div class="switcher" role="group" [attr.aria-label]="i18n.t('language.choose')">
      @for (language of languages; track language) {
        <button type="button" [class.current]="language === i18n.language()" [attr.aria-pressed]="language === i18n.language()"
                [attr.lang]="language" [attr.aria-label]="names[language]" (click)="i18n.use(language)">
          {{ language.toUpperCase() }}
        </button>
      }
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .switcher {
      display: flex;
      border: 1px solid rgba(255, 255, 255, 0.5);
      border-radius: 0.4rem;
      overflow: hidden;
    }

    button {
      min-width: 2.5rem;
      min-height: 2.5rem;
      padding: 0.25rem 0.5rem;
      border: 0;
      background: transparent;
      color: rgba(255, 255, 255, 0.85);
      font-size: 0.85rem;
    }

    button:hover,
    button:focus-visible {
      background: rgba(255, 255, 255, 0.15);
    }

    button.current {
      background: rgba(255, 255, 255, 0.25);
      color: #fff;
      font-weight: 600;
    }
  `,
})
export class LanguageSwitcher {
  protected readonly i18n = inject(I18n);
  protected readonly languages = LANGUAGES;
  protected readonly names = NAMES;
}
