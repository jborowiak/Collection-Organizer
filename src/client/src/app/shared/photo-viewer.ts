import { afterNextRender, Component, ElementRef, input, OnDestroy, output, viewChild } from '@angular/core';
import { TPipe } from '../i18n/t.pipe';
import { attachZoom, Zoom } from './zoom';

/** Full-screen photos with zoom (FR-14): pinch or wheel to zoom, drag to move, double-tap to zoom in or out. */
@Component({
  selector: 'app-photo-viewer',
  imports: [TPipe],
  template: `
    <div class="viewer" role="dialog" aria-modal="true" [attr.aria-label]="'viewer.label' | t" tabindex="-1" #root
         (keydown)="onKeyDown($event)">
      <div class="frame" #frame>
        <img [src]="photos()[index()]" [alt]="'viewer.photoOf' | t: { number: index() + 1, total: photos().length }" draggable="false" />
      </div>

      <div class="bar top">
        <span class="count">{{ index() + 1 }} / {{ photos().length }}</span>
        <button type="button" class="icon-button" [attr.aria-label]="'viewer.close' | t" (click)="closed.emit()">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6.4 5 5 6.4 10.6 12 5 17.6 6.4 19l5.6-5.6 5.6 5.6 1.4-1.4-5.6-5.6L19 6.4 17.6 5 12 10.6z" /></svg>
        </button>
      </div>

      @if (photos().length > 1) {
        <div class="bar bottom">
          <button type="button" class="icon-button" [attr.aria-label]="'viewer.previous' | t" (click)="show(-1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M15.4 5 8.4 12l7 7 1.4-1.4L11.2 12l5.6-5.6z" /></svg>
          </button>
          <button type="button" class="icon-button" [attr.aria-label]="'viewer.next' | t" (click)="show(1)">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8.6 5 7.2 6.4 12.8 12l-5.6 5.6L8.6 19l7-7z" /></svg>
          </button>
        </div>
      }
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .viewer {
      position: fixed;
      inset: 0;
      z-index: 100;
      background: #000;
      outline: none;
    }

    .frame {
      position: absolute;
      inset: 0;
      display: flex;
      align-items: center;
      justify-content: center;
      overflow: hidden;
      cursor: grab;
    }

    .frame img {
      max-width: 100%;
      max-height: 100%;
      user-select: none;
      transform-origin: center;
      will-change: transform;
    }

    .bar {
      position: absolute;
      left: 0;
      right: 0;
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 0.5rem;
      color: #fff;
      pointer-events: none;
    }

    .top {
      top: env(safe-area-inset-top);
      background: linear-gradient(rgba(0, 0, 0, 0.5), transparent);
    }

    .bottom {
      bottom: env(safe-area-inset-bottom);
      background: linear-gradient(transparent, rgba(0, 0, 0, 0.5));
    }

    .count {
      padding-left: 0.5rem;
    }

    .icon-button {
      width: 3rem;
      height: 3rem;
      display: flex;
      align-items: center;
      justify-content: center;
      border: 0;
      border-radius: 50%;
      background: rgba(0, 0, 0, 0.35);
      color: #fff;
      pointer-events: auto;
    }

    .icon-button svg {
      width: 1.75rem;
      height: 1.75rem;
      fill: currentColor;
    }
  `,
})
export class PhotoViewer implements OnDestroy {
  readonly photos = input.required<readonly string[]>();
  readonly index = input(0);
  readonly indexChange = output<number>();
  readonly closed = output();

  private readonly root = viewChild.required<ElementRef<HTMLElement>>('root');
  private readonly frame = viewChild.required<ElementRef<HTMLElement>>('frame');
  private zoom: Zoom | null = null;

  constructor() {
    afterNextRender(() => {
      this.zoom = attachZoom(this.frame().nativeElement);
      this.root().nativeElement.focus();
    });
  }

  ngOnDestroy(): void {
    this.zoom?.dispose();
  }

  protected show(step: number): void {
    const count = this.photos().length;
    this.indexChange.emit((this.index() + step + count) % count);
    this.zoom?.reset();
  }

  protected onKeyDown(e: KeyboardEvent): void {
    if (e.key === 'Escape') {
      this.closed.emit();
    } else if (e.key === 'ArrowLeft' && this.photos().length > 1) {
      this.show(-1);
    } else if (e.key === 'ArrowRight' && this.photos().length > 1) {
      this.show(1);
    }
  }
}
