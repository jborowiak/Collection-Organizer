// Zoom and pan for one image inside a frame: pinch or wheel to zoom, drag to move, double-tap to
// zoom in or back out.

const MAX_SCALE = 8;

/** Shares of the frame, so that a linked frame of another size shows the same part. */
export interface ZoomState {
  scale: number;
  x: number;
  y: number;
}

export interface Zoom {
  reset(): void;
  onChange(listener: (state: ZoomState) => void): void;
  /** Shows the given state without telling the listeners. */
  set(state: ZoomState): void;
  dispose(): void;
}

/** @param frame The visible area; the image is its first element child. */
export function attachZoom(frame: HTMLElement): Zoom {
  const image = frame.firstElementChild as HTMLElement;
  let scale = 1;
  let x = 0;
  let y = 0;
  const pointers = new Map<number, [number, number]>();
  let pinch: { distance: number } | null = null;
  let lastTap = 0;
  const listeners: ((state: ZoomState) => void)[] = [];
  let quiet = false;

  const apply = () => {
    // Keep the image covering the frame where it can, so it cannot be lost off screen.
    const w = frame.clientWidth;
    const h = frame.clientHeight;
    const maxX = Math.max(0, (image.offsetWidth * scale - w) / 2);
    const maxY = Math.max(0, (image.offsetHeight * scale - h) / 2);
    x = Math.min(maxX, Math.max(-maxX, x));
    y = Math.min(maxY, Math.max(-maxY, y));
    image.style.transform = `translate(${x}px, ${y}px) scale(${scale})`;
    if (!quiet) {
      const state = { scale, x: w ? x / w : 0, y: h ? y / h : 0 };
      listeners.forEach((listener) => listener(state));
    }
  };

  /** Zooms by a factor, keeping the point (px, py), relative to the frame's centre, in place. */
  const zoomAt = (factor: number, px: number, py: number) => {
    const next = Math.min(MAX_SCALE, Math.max(1, scale * factor));
    const f = next / scale;
    x = px - (px - x) * f;
    y = py - (py - y) * f;
    scale = next;
    apply();
  };

  const relative = (clientX: number, clientY: number): [number, number] => {
    const r = frame.getBoundingClientRect();
    return [clientX - r.left - r.width / 2, clientY - r.top - r.height / 2];
  };

  const onWheel = (e: WheelEvent) => {
    e.preventDefault();
    zoomAt(Math.exp(-e.deltaY * 0.002), ...relative(e.clientX, e.clientY));
  };

  const onDown = (e: PointerEvent) => {
    frame.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, [e.clientX, e.clientY]);
    if (pointers.size === 2) {
      const [a, b] = [...pointers.values()];
      pinch = { distance: Math.hypot(a[0] - b[0], a[1] - b[1]) };
    } else if (pointers.size === 1) {
      const now = Date.now();
      if (now - lastTap < 300) {
        const [px, py] = relative(e.clientX, e.clientY);
        if (scale > 1) {
          scale = 1;
          x = 0;
          y = 0;
          apply();
        } else {
          zoomAt(2.5, px, py);
        }
        lastTap = 0;
      } else {
        lastTap = now;
      }
    }
  };

  const onMove = (e: PointerEvent) => {
    const previous = pointers.get(e.pointerId);
    if (!previous) {
      return;
    }
    pointers.set(e.pointerId, [e.clientX, e.clientY]);
    if (pointers.size === 2 && pinch) {
      const [a, b] = [...pointers.values()];
      const distance = Math.hypot(a[0] - b[0], a[1] - b[1]);
      const [cx, cy] = relative((a[0] + b[0]) / 2, (a[1] + b[1]) / 2);
      zoomAt(distance / pinch.distance, cx, cy);
      pinch.distance = distance;
    } else if (pointers.size === 1 && scale > 1) {
      x += e.clientX - previous[0];
      y += e.clientY - previous[1];
      apply();
    }
  };

  const onUp = (e: PointerEvent) => {
    pointers.delete(e.pointerId);
    if (pointers.size < 2) {
      pinch = null;
    }
  };

  frame.style.touchAction = 'none';
  frame.addEventListener('wheel', onWheel, { passive: false });
  frame.addEventListener('pointerdown', onDown);
  frame.addEventListener('pointermove', onMove);
  frame.addEventListener('pointerup', onUp);
  frame.addEventListener('pointercancel', onUp);
  window.addEventListener('resize', apply);

  return {
    reset: () => {
      scale = 1;
      x = 0;
      y = 0;
      apply();
    },
    onChange: (listener) => listeners.push(listener),
    set: (state) => {
      quiet = true;
      scale = state.scale;
      x = state.x * frame.clientWidth;
      y = state.y * frame.clientHeight;
      apply();
      quiet = false;
    },
    dispose: () => {
      frame.removeEventListener('wheel', onWheel);
      frame.removeEventListener('pointerdown', onDown);
      frame.removeEventListener('pointermove', onMove);
      frame.removeEventListener('pointerup', onUp);
      frame.removeEventListener('pointercancel', onUp);
      window.removeEventListener('resize', apply);
    },
  };
}

/** Zooming or moving either photo does the same to the other (FR-25). */
export function linkZoom(a: Zoom, b: Zoom): void {
  a.onChange((state) => b.set(state));
  b.onChange((state) => a.set(state));
}
