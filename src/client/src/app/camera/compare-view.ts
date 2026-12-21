import { afterRenderEffect, Component, computed, effect, ElementRef, inject, input, OnDestroy, signal, untracked, viewChild } from '@angular/core';
import { ApiClient } from '../api/api-client';
import { apiMessage } from '../api/api-error';
import { ItemDetails, MatchedItem } from '../api/models';
import { CountryList } from '../countries/country-list';
import { I18n } from '../i18n/i18n';
import { Message, say } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';
import { PhotoPlaceholder } from '../shared/photo-placeholder';
import { TierBadge } from '../shared/tier-badge';
import { attachZoom, linkZoom, Zoom } from '../shared/zoom';

/**
 * The new bag next to a candidate, with synchronized zoom (FR-25). A candidate matched by name only
 * shows its description and details instead of a photo (architecture §2.4).
 */
@Component({
  selector: 'app-compare-view',
  imports: [ErrorMessage, LoadingIndicator, PhotoPlaceholder, TierBadge, TPipe],
  template: `
    <div class="compare-head">
      <h2>{{ candidate().name }}</h2>
      <div class="labels">
        <app-tier-badge [tier]="candidate().tier" />
        @if (candidate().matchMode === 'NameOnly') {
          <span class="name-only">{{ 'match.nameOnly' | t }}</span>
        }
      </div>
    </div>

    @if (error(); as error) {
      <app-error-message [message]="error" [retryable]="true" (retry)="load()" />
    } @else if (item(); as item) {
      <div class="panes" [class.single]="newPhotoUrl() === null">
        @if (newPhotoUrl(); as newPhotoUrl) {
          <figure class="pane">
            <figcaption>{{ 'compare.yourNew' | t }}</figcaption>
            <div class="frame" #newFrame>
              <img [src]="newPhotoUrl" [alt]="'compare.yourNew' | t" draggable="false" />
            </div>
          </figure>
        }

        <figure class="pane">
          <figcaption>
            {{ 'compare.inCollection' | t }}
            @if (photos().length > 1) {
              <span class="photo-switch">
                @for (photo of photos(); track $index; let index = $index) {
                  <button type="button" [class.current]="index === photoIndex()"
                          [attr.aria-label]="'compare.photo' | t: { number: index + 1 }" (click)="showPhoto(index)">{{ index + 1 }}</button>
                }
              </span>
            }
          </figcaption>
          @if (photos().length > 0) {
            <div class="frame" #candidateFrame>
              <img [src]="photos()[photoIndex()]" [alt]="candidate().name" draggable="false" />
            </div>
          } @else {
            <div class="no-photo"><app-photo-placeholder /></div>
          }
        </figure>
      </div>

      @if (photos().length > 0 && newPhotoUrl() !== null) {
        <p class="tip">{{ 'compare.tip' | t }}</p>
      }

      <dl class="details">
        @for (detail of details(); track detail[0]) {
          <div class="detail"><dt>{{ detail[0] | t }}</dt><dd>{{ detail[1] }}</dd></div>
        }
      </dl>
    } @else {
      <app-loading-indicator />
    }
  `,
  styles: `
    :host {
      display: contents;
    }

    .compare-head h2 {
      font-size: 1.3rem;
      margin-bottom: 0.25rem;
      overflow-wrap: anywhere;
    }

    .labels {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem;
      margin-bottom: 0.75rem;
    }

    .name-only {
      font-size: 0.85rem;
      color: var(--sb-muted);
    }

    /* Phone: one above the other, so each bag (long side horizontal) gets the full width. */
    .panes {
      display: grid;
      gap: 0.75rem;
    }

    .pane {
      margin: 0;
    }

    .pane figcaption {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 0.25rem;
      font-size: 0.85rem;
      color: var(--sb-muted);
    }

    .frame {
      height: 28vh;
      height: 28dvh;
      min-height: 9rem;
      display: flex;
      align-items: center;
      justify-content: center;
      overflow: hidden;
      border-radius: 0.6rem;
      background: #1d2424;
      cursor: grab;
    }

    .frame img {
      max-width: 100%;
      max-height: 100%;
      user-select: none;
      transform-origin: center;
    }

    .no-photo {
      height: 10rem;
      border-radius: 0.6rem;
      overflow: hidden;
    }

    .photo-switch {
      display: flex;
      gap: 0.25rem;
    }

    .photo-switch button {
      min-width: 2.25rem;
      min-height: 2.25rem;
      border: 1px solid var(--sb-border);
      border-radius: 0.4rem;
      background: #fff;
    }

    .photo-switch button.current {
      border-color: var(--sb-primary);
      color: var(--sb-primary);
      font-weight: 600;
    }

    .tip {
      margin: 0.4rem 0 0;
      font-size: 0.8rem;
      color: var(--sb-muted);
    }

    .details {
      display: grid;
      gap: 0.5rem;
      margin: 0.75rem 0 0;
    }

    .details dt {
      font-weight: 500;
      font-size: 0.85rem;
      color: var(--sb-muted);
    }

    .details dd {
      margin: 0;
      white-space: pre-line;
      overflow-wrap: anywhere;
    }

    @media (min-width: 768px) {
      .panes {
        grid-template-columns: 1fr 1fr;
      }

      .panes.single {
        grid-template-columns: 1fr;
      }

      .frame {
        height: 45vh;
      }
    }
  `,
})
export class CompareView implements OnDestroy {
  /** The new bag's cut-out; null for a check by name only. */
  readonly newPhotoUrl = input<string | null>(null);
  readonly candidate = input.required<MatchedItem>();

  private readonly api = inject(ApiClient);
  private readonly i18n = inject(I18n);
  private readonly newFrame = viewChild<ElementRef<HTMLElement>>('newFrame');
  private readonly candidateFrame = viewChild<ElementRef<HTMLElement>>('candidateFrame');
  private zooms: Zoom[] = [];

  protected readonly item = signal<ItemDetails | null>(null);
  protected readonly error = signal<Message | null>(null);
  protected readonly photoIndex = signal(0);

  /** Cut-outs where they exist, so both sides show the bag alone. */
  protected readonly photos = computed(() => this.item()?.photos.map((p) => p.normalizedUrl ?? p.originalUrl) ?? []);

  protected readonly details = computed(() => {
    const item = this.item();
    if (!item) {
      return [];
    }
    // Label keys of the translation files, and values.
    return [
      ['fields.description', item.description],
      ['fields.from', item.from],
      ['fields.country', CountryList.name(item.countryCode, this.i18n.language())],
      ['fields.city', item.city],
      ['fields.year', item.yearAcquired == null ? null : String(item.yearAcquired)],
      ['fields.tags', item.tags],
    ].filter((d): d is [string, string] => d[1] != null && d[1].trim() !== '');
  });

  constructor() {
    effect(() => {
      const id = this.candidate().itemId;
      untracked(() => {
        if (this.item()?.id !== id) {
          void this.load();
        }
      });
    });

    // Zoom goes on once the photos are shown; both follow each other when there are two.
    afterRenderEffect(() => {
      const candidate = this.candidateFrame()?.nativeElement;
      const mine = this.newFrame()?.nativeElement;
      this.disposeZoom();
      if (!candidate) {
        return;
      }
      const theirs = attachZoom(candidate);
      this.zooms.push(theirs);
      if (mine) {
        const zoom = attachZoom(mine);
        this.zooms.push(zoom);
        linkZoom(zoom, theirs);
      }
    });
  }

  ngOnDestroy(): void {
    this.disposeZoom();
  }

  protected async load(): Promise<void> {
    this.error.set(null);
    this.item.set(null);
    this.photoIndex.set(0);
    try {
      const item = await this.api.getItem(this.candidate().itemId);
      this.item.set(item);
      if (item === null) {
        this.error.set(say('item.gone'));
      }
    } catch (e) {
      this.error.set(apiMessage(e));
    }
  }

  protected showPhoto(index: number): void {
    this.photoIndex.set(index);
    this.zooms.forEach((zoom) => zoom.reset());
  }

  private disposeZoom(): void {
    this.zooms.forEach((zoom) => zoom.dispose());
    this.zooms = [];
  }
}
