import { afterRenderEffect, Component, ElementRef, input, output, viewChild } from '@angular/core';
import { TPipe } from '../i18n/t.pipe';

/** A question that must be answered before something is deleted. Shown while `visible` is true. */
@Component({
  selector: 'app-confirm-dialog',
  imports: [TPipe],
  template: `
    @if (visible()) {
      <!-- A tap beside the dialog cancels; keyboards use Escape or the Cancel button. -->
      <!-- eslint-disable-next-line @angular-eslint/template/click-events-have-key-events, @angular-eslint/template/interactive-supports-focus -->
      <div class="backdrop" (click)="cancelIfIdle()">
        <div class="dialog" role="alertdialog" aria-modal="true" aria-labelledby="confirm-title" tabindex="-1"
             (click)="$event.stopPropagation()" (keydown.escape)="cancelIfIdle()">
          <h2 id="confirm-title">{{ title() }}</h2>
          <p>{{ message() }}</p>
          <div class="buttons">
            <button type="button" class="btn btn-outline-secondary btn-lg" (click)="cancelIfIdle()" [disabled]="busy()">{{ 'common.cancel' | t }}</button>
            <button type="button" class="btn btn-danger btn-lg" (click)="confirmed.emit()" [disabled]="busy()" #confirm>
              @if (busy()) {
                <span class="spinner-border spinner-border-sm" aria-hidden="true"></span>
              }
              {{ confirmText() ?? ('common.delete' | t) }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
  styles: `
    :host {
      display: contents;
    }

    .backdrop {
      position: fixed;
      inset: 0;
      z-index: 100;
      display: flex;
      align-items: flex-end;
      justify-content: center;
      background: rgba(0, 0, 0, 0.45);
    }

    /* On a phone the dialog rises from the bottom, where the thumb is. */
    .dialog {
      width: 100%;
      max-width: 28rem;
      padding: 1.25rem 1.25rem calc(1.25rem + env(safe-area-inset-bottom));
      border-radius: 1rem 1rem 0 0;
      background: #fff;
    }

    .dialog h2 {
      font-size: 1.25rem;
    }

    .buttons {
      display: flex;
      flex-direction: column-reverse;
      gap: 0.6rem;
    }

    @media (min-width: 576px) {
      .backdrop {
        align-items: center;
      }

      .dialog {
        border-radius: 1rem;
      }

      .buttons {
        flex-direction: row;
        justify-content: flex-end;
      }
    }
  `,
})
export class ConfirmDialog {
  readonly visible = input(false);
  readonly title = input.required<string>();
  readonly message = input.required<string>();
  /** The confirm button's text; "Delete" when not given. */
  readonly confirmText = input<string | null>(null);

  /** While true, the buttons are disabled (the confirmed action is running). */
  readonly busy = input(false);

  readonly confirmed = output();
  readonly cancelled = output();

  private readonly confirmButton = viewChild<ElementRef<HTMLButtonElement>>('confirm');
  private focused = false;

  constructor() {
    afterRenderEffect(() => {
      const button = this.confirmButton();
      if (this.visible() && button && !this.focused) {
        this.focused = true;
        button.nativeElement.focus();
      } else if (!this.visible()) {
        this.focused = false;
      }
    });
  }

  protected cancelIfIdle(): void {
    if (!this.busy()) {
      this.cancelled.emit();
    }
  }
}
