import { Component, computed, input } from '@angular/core';
import { TPipe } from '../i18n/t.pipe';

/** Stands in for a missing photo in lists and detail views (FR-07). */
@Component({
  selector: 'app-photo-placeholder',
  imports: [TPipe],
  template: `
    <div class="placeholder-photo" [class.processing]="processing()" role="img" [attr.aria-label]="text() | t">
      <svg viewBox="0 0 24 24" aria-hidden="true">
        @if (processing()) {
          <path d="M12 4a8 8 0 1 0 8 8h-2a6 6 0 1 1-6-6V4z" />
        } @else {
          <path d="M4 5h16v14H4zM6 7v8l4-4 3 3 2-2 3 3V7zM15.5 8.5a1.5 1.5 0 1 1 0 3 1.5 1.5 0 0 1 0-3z" />
        }
      </svg>
      <span>{{ text() | t }}</span>
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .placeholder-photo {
      width: 100%;
      height: 100%;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 0.25rem;
      background: repeating-linear-gradient(135deg, #eef2f2, #eef2f2 10px, #e6ecec 10px, #e6ecec 20px);
      color: var(--sb-muted);
      font-size: 0.8rem;
    }

    .placeholder-photo svg {
      width: 2.5rem;
      height: 2.5rem;
      fill: currentColor;
      opacity: 0.6;
    }

    .processing svg {
      animation: spin 1.2s linear infinite;
    }

    @keyframes spin {
      to {
        transform: rotate(360deg);
      }
    }
  `,
})
export class PhotoPlaceholder {
  /** The item has a photo that is still being processed, rather than none. */
  readonly processing = input(false);

  protected readonly text = computed(() => (this.processing() ? 'photo.processing' : 'photo.none'));
}
