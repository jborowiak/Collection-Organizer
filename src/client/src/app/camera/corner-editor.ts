import { Component, ElementRef, inject, input, OnDestroy, output, viewChild } from '@angular/core';
import { I18n } from '../i18n/i18n';
import { TPipe } from '../i18n/t.pipe';
import { ordered, Point, toPoints, toShares } from './photo-tools';

const SVG_NS = 'http://www.w3.org/2000/svg';
const ZOOM = 2.5;
const LOUPE_SIZE = 120;
/** Keys of the translation files, in the order of the corners. */
const LABELS = ['corners.topLeft', 'corners.topRight', 'corners.bottomRight', 'corners.bottomLeft'];

/**
 * The photo with four draggable corners, like a document scanner (FR-21). Positions are shares of
 * the photo (0..1), so the editor works at any size. While a corner is dragged, a magnifier above
 * the finger shows the spot under it.
 */
@Component({
  selector: 'app-corner-editor',
  imports: [TPipe],
  template: `
    <div class="stage-wrap">
      <div class="stage" #stage>
        <img [src]="photoUrl()" [alt]="'corners.photoAlt' | t" draggable="false" (load)="attach()" />
      </div>
    </div>
  `,
  styles: `
    :host {
      display: contents;
    }

    .stage-wrap {
      text-align: center;
      /* Room for the handles, which reach past the photo's edge. */
      padding: 1.25rem;
      background: #1d2424;
      border-radius: 0.6rem;
    }

    .stage {
      position: relative;
      display: inline-block;
      max-width: 100%;
      vertical-align: top;
      user-select: none;
    }

    .stage img {
      display: block;
      max-width: 100%;
      /* Leaves room on a phone for the cut-out preview and the buttons below. */
      max-height: 42vh;
      max-height: 42dvh;
    }

    .stage ::ng-deep .corner-overlay {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      pointer-events: none;
    }

    .stage ::ng-deep .corner-shade {
      fill: rgba(0, 0, 0, 0.45);
    }

    .stage ::ng-deep .corner-outline {
      fill: none;
      stroke: var(--sb-accent);
      stroke-width: 2.5;
    }

    /* A large target for the finger around a small visible dot. */
    .stage ::ng-deep .corner-handle {
      position: absolute;
      width: 3rem;
      height: 3rem;
      transform: translate(-50%, -50%);
      border-radius: 50%;
      touch-action: none;
      cursor: grab;
      z-index: 2;
    }

    .stage ::ng-deep .corner-handle::after {
      content: "";
      position: absolute;
      inset: 0.8rem;
      border-radius: 50%;
      background: rgba(255, 255, 255, 0.25);
      border: 3px solid var(--sb-accent);
      box-shadow: 0 0 0 1px rgba(0, 0, 0, 0.4);
    }

    .stage ::ng-deep .corner-handle.active::after {
      inset: 1.1rem;
      background: transparent;
    }

    .stage ::ng-deep .corner-loupe {
      display: none;
      position: absolute;
      width: 120px;
      height: 120px;
      border-radius: 50%;
      border: 3px solid #fff;
      box-shadow: 0 2px 10px rgba(0, 0, 0, 0.5);
      background-repeat: no-repeat;
      pointer-events: none;
      z-index: 3;
    }

    /* Crosshair in the magnifier: the exact spot of the corner. */
    .stage ::ng-deep .corner-loupe::before,
    .stage ::ng-deep .corner-loupe::after {
      content: "";
      position: absolute;
      background: var(--sb-accent);
    }

    .stage ::ng-deep .corner-loupe::before {
      left: 50%;
      top: 30%;
      bottom: 30%;
      width: 2px;
      margin-left: -1px;
    }

    .stage ::ng-deep .corner-loupe::after {
      top: 50%;
      left: 30%;
      right: 30%;
      height: 2px;
      margin-top: -1px;
    }
  `,
})
export class CornerEditor implements OnDestroy {
  readonly photoUrl = input.required<string>();
  /** Eight shares: x and y of top left, top right, bottom right, bottom left. Read when the photo has loaded. */
  readonly corners = input.required<readonly number[]>();
  /** After each drag, with the corners in order again. */
  readonly cornersChange = output<number[]>();

  private readonly i18n = inject(I18n);
  private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');
  private dispose: (() => void) | null = null;

  ngOnDestroy(): void {
    this.dispose?.();
  }

  /** The handles go on once the photo has its size. */
  protected attach(): void {
    if (this.dispose) {
      return;
    }
    const stage = this.stage().nativeElement;
    const image = stage.querySelector('img')!;
    let points: Point[] = toPoints(this.corners());

    const svg = document.createElementNS(SVG_NS, 'svg');
    svg.setAttribute('viewBox', '0 0 100 100');
    svg.setAttribute('preserveAspectRatio', 'none');
    svg.setAttribute('class', 'corner-overlay');
    const shade = document.createElementNS(SVG_NS, 'path');
    shade.setAttribute('fill-rule', 'evenodd');
    shade.setAttribute('class', 'corner-shade');
    const outline = document.createElementNS(SVG_NS, 'polygon');
    outline.setAttribute('class', 'corner-outline');
    outline.setAttribute('vector-effect', 'non-scaling-stroke');
    svg.append(shade, outline);
    stage.append(svg);

    const handles = LABELS.map((label) => {
      const handle = document.createElement('div');
      handle.className = 'corner-handle';
      handle.setAttribute('role', 'slider');
      handle.setAttribute('aria-label', this.i18n.t(label));
      stage.append(handle);
      return handle;
    });

    const loupe = document.createElement('div');
    loupe.className = 'corner-loupe';
    stage.append(loupe);

    const draw = () => {
      const pct = points.map((p) => [p[0] * 100, p[1] * 100]);
      outline.setAttribute('points', pct.map((p) => p.join(',')).join(' '));
      shade.setAttribute('d', `M0,0H100V100H0Z M${pct.map((p) => p.join(',')).join(' L')}Z`);
      handles.forEach((handle, i) => {
        handle.style.left = `${pct[i][0]}%`;
        handle.style.top = `${pct[i][1]}%`;
      });
    };

    const showLoupe = (point: Point) => {
      const w = stage.clientWidth;
      const h = stage.clientHeight;
      const px = point[0] * w;
      const py = point[1] * h;
      loupe.style.display = 'block';
      loupe.style.backgroundImage = `url("${image.src}")`;
      loupe.style.backgroundSize = `${w * ZOOM}px ${h * ZOOM}px`;
      loupe.style.backgroundPosition = `${LOUPE_SIZE / 2 - px * ZOOM}px ${LOUPE_SIZE / 2 - py * ZOOM}px`;
      // Above the finger; below it when the corner is near the top.
      const above = py - LOUPE_SIZE - 40;
      loupe.style.left = `${Math.min(w - LOUPE_SIZE, Math.max(0, px - LOUPE_SIZE / 2))}px`;
      loupe.style.top = `${above >= -stage.getBoundingClientRect().top + 8 ? above : py + 40}px`;
    };

    let dragging: { index: number; pointerId: number; dx: number; dy: number } | null = null;

    const onDown = (e: PointerEvent) => {
      const index = handles.indexOf(e.target as HTMLDivElement);
      if (index < 0) return;
      e.preventDefault();
      handles[index].setPointerCapture(e.pointerId);
      const rect = stage.getBoundingClientRect();
      // Keep the distance between finger and corner, so the corner does not jump under the finger.
      dragging = {
        index,
        pointerId: e.pointerId,
        dx: points[index][0] - (e.clientX - rect.left) / rect.width,
        dy: points[index][1] - (e.clientY - rect.top) / rect.height,
      };
      handles[index].classList.add('active');
      showLoupe(points[index]);
    };

    const onMove = (e: PointerEvent) => {
      if (!dragging || e.pointerId !== dragging.pointerId) return;
      const rect = stage.getBoundingClientRect();
      const x = Math.min(1, Math.max(0, (e.clientX - rect.left) / rect.width + dragging.dx));
      const y = Math.min(1, Math.max(0, (e.clientY - rect.top) / rect.height + dragging.dy));
      points[dragging.index] = [x, y];
      draw();
      showLoupe(points[dragging.index]);
    };

    const onUp = (e: PointerEvent) => {
      if (!dragging || e.pointerId !== dragging.pointerId) return;
      handles[dragging.index].classList.remove('active');
      dragging = null;
      loupe.style.display = 'none';
      points = ordered(points);
      draw();
      this.cornersChange.emit(toShares(points));
    };

    stage.addEventListener('pointerdown', onDown);
    stage.addEventListener('pointermove', onMove);
    stage.addEventListener('pointerup', onUp);
    stage.addEventListener('pointercancel', onUp);
    draw();

    this.dispose = () => {
      stage.removeEventListener('pointerdown', onDown);
      stage.removeEventListener('pointermove', onMove);
      stage.removeEventListener('pointerup', onUp);
      stage.removeEventListener('pointercancel', onUp);
      svg.remove();
      loupe.remove();
      handles.forEach((h) => h.remove());
    };
  }
}
