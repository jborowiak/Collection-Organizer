import { computed, Injectable, signal } from '@angular/core';
import { CollectionStats, CountryCount, ItemSort, ItemSummary } from '../api/models';

/**
 * Kept items are reused only this long: their photo links are valid for 15 minutes
 * (architecture §7, SAS URLs).
 */
export const MAX_AGE_MS = 10 * 60 * 1000;

/**
 * What the collection page showed last: filter, sort and the items loaded so far. Lets "back"
 * from an item return to the same place instead of starting from the top. Lives as long as the
 * app's tab.
 */
@Injectable({ providedIn: 'root' })
export class CollectionBrowseState {
  readonly name = signal('');
  readonly withoutPhotoOnly = signal(false);

  /** A country code, NO_COUNTRY, or null for all countries. */
  readonly country = signal<string | null>(null);

  /** The countries to choose from, with the number of items; loaded with the stats. */
  readonly countries = signal<CountryCount[] | null>(null);

  readonly sort = signal<ItemSort>('Newest');
  readonly items = signal<ItemSummary[]>([]);

  /**
   * The last collection stats, shown at once on return, so that the page above the list has its
   * final height when the scroll position is restored.
   */
  readonly stats = signal<CollectionStats | null>(null);

  /** Matching items on all pages; null before the first page has loaded. */
  readonly total = signal<number | null>(null);

  /** The last page loaded; 0 before the first. */
  readonly loadedPages = signal(0);

  loadedAt = 0;

  readonly hasMore = computed(() => {
    const total = this.total();
    return total === null || this.items().length < total;
  });

  /** @param now Milliseconds since 1970, for tests. */
  isFresh(now = Date.now()): boolean {
    return this.loadedPages() > 0 && now - this.loadedAt < MAX_AGE_MS;
  }

  /** Forgets the loaded items, keeping filter and sort. */
  clear(): void {
    this.items.set([]);
    this.total.set(null);
    this.loadedPages.set(0);
  }
}
