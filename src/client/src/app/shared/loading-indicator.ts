import { Component, input } from '@angular/core';
import { TPipe } from '../i18n/t.pipe';

@Component({
  selector: 'app-loading-indicator',
  imports: [TPipe],
  template: `
    <div class="loading" role="status">
      <span class="spinner-border spinner-border-sm" aria-hidden="true"></span>
      <span>{{ text() | t }}</span>
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .loading {
      display: flex;
      align-items: center;
      gap: 0.6rem;
      padding: 1.5rem 0;
      color: var(--sb-muted);
    }
  `,
})
export class LoadingIndicator {
  /** A key of the translation files. */
  readonly text = input('common.loading');
}
