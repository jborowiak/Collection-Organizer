import { Component, input, output } from '@angular/core';
import { Message } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';

@Component({
  selector: 'app-error-message',
  imports: [TPipe],
  template: `
    <div class="alert alert-warning error" role="alert">
      <span>{{ message() | t }}</span>
      @if (retryable()) {
        <button type="button" class="btn btn-outline-dark btn-sm" (click)="retry.emit()">{{ 'common.tryAgain' | t }}</button>
      }
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .error {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
  `,
})
export class ErrorMessage {
  /** A key of the translation files, or a message. */
  readonly message = input.required<string | Message>();

  /** When true, a "Try again" button emits `retry`. */
  readonly retryable = input(false);
  readonly retry = output();
}
