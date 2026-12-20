import { Component, input } from '@angular/core';

@Component({
  selector: 'app-loading-indicator',
  template: `
    <div class="loading" role="status">
      <span class="spinner-border spinner-border-sm" aria-hidden="true"></span>
      <span>{{ text() }}</span>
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
  readonly text = input('Loading…');
}
