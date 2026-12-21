import { Component, inject, input, OnDestroy, output, signal } from '@angular/core';
import { ApiClient } from '../api/api-client';
import { ApiError, firstFieldError } from '../api/api-error';
import { Message, say } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';
import { CameraService, CapturedBag, CapturedPhoto } from './camera.service';
import { CornerEditor } from './corner-editor';
import { CutOut, downscale, flatten, revokeUrls } from './photo-tools';

// The same limits as the API (JPEG, PNG or WebP up to 20 MB).
const MAX_BYTES = 20 * 1024 * 1024;
const TYPES = ['image/jpeg', 'image/png', 'image/webp'];
const WHOLE_PHOTO: readonly number[] = [0, 0, 1, 0, 1, 1, 0, 1];

type Stage = 'choose' | 'detecting' | 'adjust';

/** Take or pick a photo, then set the bag's corners (FR-20, FR-21). Hands over a {@link CapturedBag}. */
@Component({
  selector: 'app-photo-capture',
  imports: [CornerEditor, ErrorMessage, LoadingIndicator, TPipe],
  template: `
    @switch (stage()) {
      @case ('choose') {
        <p class="hint">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 4 7.2 6H4v14h16V6h-3.2L15 4zm3 4.5a4.5 4.5 0 1 1 0 9 4.5 4.5 0 0 1 0-9zm0 2a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5z" /></svg>
          {{ hint() | t }}
        </p>
        @if (error(); as error) {
          <app-error-message [message]="error" />
        }

        <!-- Stay enabled while the picker is open: a browser that does not report "cancel" would otherwise leave them dead. -->
        <div class="buttons">
          <button type="button" class="btn btn-primary btn-lg" (click)="getPhoto(true)">{{ 'capture.take' | t }}</button>
          <button type="button" class="btn btn-outline-primary btn-lg" (click)="getPhoto(false)">{{ 'capture.choose' | t }}</button>
          @if (skippable()) {
            <button type="button" class="btn btn-link" (click)="skip.emit()">{{ 'capture.skip' | t }}</button>
          }
        </div>
      }
      @case ('detecting') {
        <app-loading-indicator text="capture.finding" />
      }
      @case ('adjust') {
        <p class="instructions">
          @if (found()) {
            <span>{{ 'capture.checkCorners' | t }}</span>
          } @else {
            <span class="warn">{{ 'capture.notFound' | t }}</span>
          }
        </p>
        <app-corner-editor [photoUrl]="photoUrl()!" [corners]="corners" (cornersChange)="onCornersChanged($event)" />

        <div class="cut-out">
          <span>{{ 'capture.cutOut' | t }}</span>
          @if (cutOut(); as cutOut) {
            <img [src]="cutOut.url" [alt]="'capture.cutOutAlt' | t" />
          }
        </div>

        <div class="buttons sticky-actions">
          <button type="button" class="btn btn-outline-secondary btn-lg" (click)="retake()">{{ 'capture.retake' | t }}</button>
          <button type="button" class="btn btn-primary btn-lg" (click)="use()" [disabled]="cutOut() === null">{{ 'capture.use' | t }}</button>
        </div>
      }
    }
  `,
  styles: `
    :host {
      display: contents;
    }

    .hint {
      display: flex;
      align-items: center;
      gap: 0.6rem;
      padding: 0.75rem 1rem;
      border-radius: 0.6rem;
      background: #fff4e0;
      color: #6b4a12;
      font-weight: 500;
    }

    .hint svg {
      flex: none;
      width: 1.75rem;
      height: 1.75rem;
      fill: currentColor;
    }

    .instructions {
      margin-bottom: 0.6rem;
    }

    .warn {
      color: #9a3412;
      font-weight: 500;
    }

    .buttons {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }

    .cut-out {
      margin: 0.75rem 0;
      font-size: 0.85rem;
      color: var(--sb-muted);
    }

    .cut-out img {
      display: block;
      max-width: 100%;
      max-height: 7rem;
      margin-top: 0.25rem;
      border-radius: 0.3rem;
      border: 1px solid var(--sb-border);
    }

    /* The main buttons stay within reach of the thumb, above the bottom navigation (NFR-06). */
    .sticky-actions {
      position: sticky;
      bottom: calc(4.25rem + env(safe-area-inset-bottom));
      flex-direction: row;
      padding: 0.5rem 0;
      background: var(--sb-background);
      z-index: 5;
    }

    .sticky-actions .btn {
      flex: 1;
    }

    @media (min-width: 576px) {
      .buttons {
        flex-direction: row;
        flex-wrap: wrap;
      }
    }

    @media (min-width: 768px) {
      .sticky-actions {
        bottom: 0;
      }
    }
  `,
})
export class PhotoCapture implements OnDestroy {
  /** What to photograph, shown above the buttons: a key of the translation files. */
  readonly hint = input('capture.hint');
  /** Shows a "Skip photo" button, which emits `skip`. */
  readonly skippable = input(false);
  /** Receives the photo and its corners; it then owns the photo's URLs. */
  readonly captured = output<CapturedBag>();
  readonly skip = output();

  private readonly camera = inject(CameraService);
  private readonly api = inject(ApiClient);

  protected readonly stage = signal<Stage>('choose');
  protected readonly error = signal<Message | null>(null);
  protected readonly photoUrl = signal<string | null>(null);
  protected readonly cutOut = signal<CutOut | null>(null);
  protected readonly found = signal(false);
  protected corners: readonly number[] = WHOLE_PHOTO;
  private photo: CapturedPhoto | null = null;

  ngOnDestroy(): void {
    this.discard();
  }

  protected async getPhoto(camera: boolean): Promise<void> {
    this.error.set(null);
    const photo = camera ? await this.camera.takePhoto() : await this.camera.choosePhoto();
    if (!photo) {
      return;
    }
    if (!TYPES.includes(photo.contentType)) {
      this.error.set(say('capture.wrongType'));
      return;
    }
    if (photo.content.size > MAX_BYTES) {
      this.error.set(say('capture.tooLarge'));
      return;
    }

    this.stage.set('detecting');
    this.photo = photo;
    const url = URL.createObjectURL(photo.content);
    this.photoUrl.set(url);

    let small: Blob;
    try {
      // A small copy is enough to find the corners, and much quicker to send.
      small = await downscale(url, 1024);
    } catch {
      this.fail(say('capture.cannotShow'));
      return;
    }

    try {
      const detected = await this.api.detectCorners({ content: small, contentType: 'image/jpeg' });
      this.found.set(detected.found);
      this.corners = detected.corners.length === 8 ? detected.corners : WHOLE_PHOTO;
    } catch (e) {
      if (!(e instanceof ApiError)) {
        throw e;
      }
      const fieldError = firstFieldError(e);
      if (fieldError !== null) {
        // The server could not read the photo at all.
        this.fail(fieldError);
        return;
      }
      // Without the server the user can still set the corners by hand.
      this.found.set(false);
      this.corners = WHOLE_PHOTO;
    }

    this.cutOut.set(await this.tryFlatten(this.corners));
    this.stage.set('adjust');
  }

  protected async onCornersChanged(corners: number[]): Promise<void> {
    this.corners = corners;
    const previous = this.cutOut();
    this.cutOut.set(await this.tryFlatten(corners));
    revokeUrls(previous?.url, previous?.compareUrl);
  }

  protected use(): void {
    const cutOut = this.cutOut()!;
    const bag: CapturedBag = {
      photo: this.photo!,
      corners: this.corners,
      photoUrl: this.photoUrl()!,
      cutOutUrl: cutOut.url,
      compareUrl: cutOut.compareUrl,
    };
    // Handed over: the receiver frees the URLs now.
    this.photo = null;
    this.photoUrl.set(null);
    this.cutOut.set(null);
    this.corners = WHOLE_PHOTO;
    this.stage.set('choose');
    this.captured.emit(bag);
  }

  protected retake(): void {
    this.discard();
    this.stage.set('choose');
  }

  /** Corners on top of each other enclose no area; "Use this photo" waits for better ones. */
  private async tryFlatten(corners: readonly number[]): Promise<CutOut | null> {
    try {
      return await flatten(this.photoUrl()!, corners);
    } catch {
      return null;
    }
  }

  private fail(message: Message): void {
    this.discard();
    this.error.set(message);
    this.stage.set('choose');
  }

  private discard(): void {
    const cutOut = this.cutOut();
    revokeUrls(this.photoUrl(), cutOut?.url, cutOut?.compareUrl);
    this.photo = null;
    this.photoUrl.set(null);
    this.cutOut.set(null);
    this.corners = WHOLE_PHOTO;
  }
}
