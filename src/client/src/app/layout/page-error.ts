import { ErrorHandler, inject, Injectable, signal } from '@angular/core';

/** Whether the current page failed; the shell then shows an error with "Try again" instead of it. */
@Injectable({ providedIn: 'root' })
export class PageError {
  readonly failed = signal(false);
}

/** Like Blazor's ErrorBoundary around the page: an unexpected error replaces the page with a message. */
@Injectable()
export class PageErrorHandler implements ErrorHandler {
  private readonly pageError = inject(PageError);

  handleError(error: unknown): void {
    console.error(error);
    this.pageError.failed.set(true);
  }
}
