// Returning to the same place on the collection page.
//
// The child at the top of the screen and how far below the top it was. A pixel position would not
// do: children far off screen are only estimated in size (content-visibility), so the same pixel
// position can show other children after returning.
let anchor: { id: string; top: number } | null = null;

/** The first child whose bottom is below the top of the screen (the children are in order). */
function firstVisible(list: HTMLElement): HTMLElement | null {
  const children = list.children;
  let low = 0;
  let high = children.length - 1;
  let found: HTMLElement | null = null;
  while (low <= high) {
    const middle = (low + high) >> 1;
    const child = children[middle] as HTMLElement;
    if (child.getBoundingClientRect().bottom > 0) {
      found = child;
      high = middle - 1;
    } else {
      low = middle + 1;
    }
  }
  return found;
}

/**
 * Remembers which child of the list is at the top of the screen while the list is on the page.
 * Navigating away first removes the list and then scrolls to the top, so that is not remembered.
 * Children carry their identity in data-id.
 * @returns A function that stops tracking.
 */
export function trackScroll(list: HTMLElement): () => void {
  let scheduled = false;
  const onScroll = () => {
    if (scheduled) {
      return;
    }
    scheduled = true;
    requestAnimationFrame(() => {
      scheduled = false;
      if (!list.isConnected) {
        return;
      }
      const child = window.scrollY > 0 ? firstVisible(list) : null;
      anchor = child?.dataset['id'] ? { id: child.dataset['id'], top: child.getBoundingClientRect().top } : null;
    });
  };
  window.addEventListener('scroll', onScroll, { passive: true });
  return () => window.removeEventListener('scroll', onScroll);
}

/** Frames in which the position is set again, while the tiles near it get their real sizes. */
const RESTORE_FRAMES = 3;

export function restoreScroll(list: HTMLElement): void {
  const saved = anchor;
  const child = saved && [...list.children].find((c) => (c as HTMLElement).dataset['id'] === saved.id);
  if (!saved || !child) {
    return;
  }
  const place = () => {
    // Instant: Bootstrap makes scrolling smooth, and a second smooth scroll would cut off the first.
    child.scrollIntoView({ block: 'start', behavior: 'instant' });
    window.scrollBy({ top: -saved.top, behavior: 'instant' });
  };
  // Tiles off screen have only estimated sizes (content-visibility); those that come near the
  // screen are measured in the next frames and would push the tile away, so place it again.
  let frames = RESTORE_FRAMES;
  const again = () => {
    if (!child.isConnected) {
      return;
    }
    place();
    if (--frames > 0) {
      requestAnimationFrame(again);
    }
  };
  place();
  requestAnimationFrame(again);
}

export function forgetScroll(): void {
  anchor = null;
}

/** Back to the top at once, for a new filter or another page. */
export function toTop(): void {
  window.scrollTo({ top: 0, behavior: 'instant' });
}
