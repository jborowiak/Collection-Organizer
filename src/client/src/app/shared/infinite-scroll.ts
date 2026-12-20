import { ApplicationRef, Directive, ElementRef, inject, input, OnDestroy, OnInit } from '@angular/core';

/** How far below the screen the next page starts loading. */
const MARGIN_PX = 600;

/**
 * On an empty element placed after a list: asks for more whenever it comes near the screen.
 * `appInfiniteScroll` loads and shows the next page and resolves to false when there was nothing
 * more to load; it is not called again while a call is running.
 */
@Directive({ selector: '[appInfiniteScroll]' })
export class InfiniteScroll implements OnInit, OnDestroy {
  readonly appInfiniteScroll = input.required<() => Promise<boolean>>();

  private readonly sentinel = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly appRef = inject(ApplicationRef);
  private observer: IntersectionObserver | null = null;
  private loading = false;
  private destroyed = false;

  ngOnInit(): void {
    this.observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) {
          void this.onVisible();
        }
      },
      { rootMargin: `${MARGIN_PX}px 0px` },
    );
    this.observer.observe(this.sentinel);
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.observer?.disconnect();
  }

  private async onVisible(): Promise<void> {
    if (this.loading) {
      return;
    }
    this.loading = true;
    try {
      // On a tall screen one page may not reach the bottom; the observer does not report a
      // sentinel that stays in view, so keep loading while it is near.
      while ((await this.appInfiniteScroll()()) && !this.destroyed) {
        // Show the new items first (as Blazor's StateHasChanged did), so that "near" is measured
        // after them, not before.
        this.appRef.tick();
        if (!this.isNear()) {
          break;
        }
      }
    } finally {
      this.loading = false;
    }
  }

  /** Whether the sentinel is still near the screen, e.g. after a page of items turned out short. */
  private isNear(): boolean {
    return this.sentinel.getBoundingClientRect().top < window.innerHeight + MARGIN_PX;
  }
}
