import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-error-message',
  template: `
    <div class="alert alert-warning error" role="alert">
      <span>{{ message() }}</span>
      @if (retryable()) {
        <button type="button" class="btn btn-outline-dark btn-sm" (click)="retry.emit()">Try again</button>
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
  readonly message = input.required<string>();

  /** When true, a "Try again" button emits `retry`. */
  readonly retryable = input(false);
  readonly retry = output();
}
