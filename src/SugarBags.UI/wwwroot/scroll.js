// Infinite scroll and returning to the same place, for the collection page.

/**
 * Calls dotNet.invokeMethodAsync('OnVisible') whenever the sentinel element comes near the screen.
 * @returns {{ dispose: () => void }}
 */
export function observe(sentinel, dotNet) {
    const observer = new IntersectionObserver(entries => {
        if (entries.some(e => e.isIntersecting)) {
            dotNet.invokeMethodAsync('OnVisible');
        }
    }, { rootMargin: '600px 0px' });
    observer.observe(sentinel);
    return { dispose: () => observer.disconnect() };
}

/** Whether the sentinel is still near the screen, e.g. after a page of items turned out short. */
export function isNear(sentinel) {
    const rect = sentinel.getBoundingClientRect();
    return rect.top < window.innerHeight + 600;
}

// The child at the top of the screen and how far below the top it was. A pixel position would not
// do: children far off screen are only estimated in size (content-visibility), so the same pixel
// position can show other children after returning.
let anchor = null;

/** The first child whose bottom is below the top of the screen (the children are in order). */
function firstVisible(list) {
    const children = list.children;
    let low = 0, high = children.length - 1, found = null;
    while (low <= high) {
        const middle = (low + high) >> 1;
        if (children[middle].getBoundingClientRect().bottom > 0) {
            found = children[middle];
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
 */
export function trackScroll(list) {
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
            anchor = child ? { id: child.dataset.id, top: child.getBoundingClientRect().top } : null;
        });
    };
    window.addEventListener('scroll', onScroll, { passive: true });
    return { dispose: () => window.removeEventListener('scroll', onScroll) };
}

export function restoreScroll(list) {
    const child = anchor && [...list.children].find(c => c.dataset.id === anchor.id);
    if (child) {
        // Instant: Bootstrap makes scrolling smooth, and a second smooth scroll would cut off the first.
        child.scrollIntoView({ block: 'start', behavior: 'instant' });
        window.scrollBy({ top: -anchor.top, behavior: 'instant' });
    }
}

export function forgetScroll() {
    anchor = null;
}

/** Back to the top at once, for a new filter. */
export function toTop() {
    window.scrollTo({ top: 0, behavior: 'instant' });
}
