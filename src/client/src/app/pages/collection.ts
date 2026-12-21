import { afterNextRender, Component, computed, ElementRef, inject, OnDestroy, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiClient } from '../api/api-client';
import { ApiError } from '../api/api-error';
import { CountryCount, ItemSort, NO_COUNTRY } from '../api/models';
import { CollectionBrowseState } from '../collection/collection-browse-state';
import { forgetScroll, restoreScroll, toTop, trackScroll } from '../collection/scroll-position';
import { CountryList } from '../countries/country-list';
import { I18n } from '../i18n/i18n';
import { Message } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ErrorMessage } from '../shared/error-message';
import { InfiniteScroll } from '../shared/infinite-scroll';
import { LoadingIndicator } from '../shared/loading-indicator';
import { PhotoPlaceholder } from '../shared/photo-placeholder';

/** Wait until typing pauses, so that not every letter asks the server. */
const FILTER_DELAY_MS = 300;

@Component({
  selector: 'app-collection',
  imports: [RouterLink, ErrorMessage, InfiniteScroll, LoadingIndicator, PhotoPlaceholder, TPipe],
  templateUrl: './collection.html',
  styleUrl: './collection.css',
})
export class Collection implements OnDestroy {
  private readonly api = inject(ApiClient);
  protected readonly state = inject(CollectionBrowseState);
  private readonly grid = viewChild.required<ElementRef<HTMLElement>>('grid');

  protected readonly stats = signal(this.state.stats());
  protected readonly i18n = inject(I18n);
  protected readonly error = signal<Message | null>(null);
  protected readonly loading = signal(false);
  protected readonly noCountry = NO_COUNTRY;

  /** The countries of the items in the language's order (the API sends the English one); those without a country last. */
  protected readonly countries = computed(() => {
    const order = new Map(CountryList.all(this.i18n.language()).map((c, i) => [c.code, i]));
    const rank = (code: string | null) => (code === null ? Infinity : (order.get(code) ?? Infinity));
    return [...(this.state.countries() ?? [])].sort((a, b) => rank(a.code) - rank(b.code));
  });

  protected readonly isFiltered = computed(
    () => this.state.name().trim() !== '' || this.state.withoutPhotoOnly() || this.state.country() !== null,
  );
  protected readonly coveragePercent = computed(() => Math.round((this.stats()?.shareWithPhotos ?? 0) * 100));

  private restored: boolean;
  private stopTracking: (() => void) | null = null;
  private filterTimer: ReturnType<typeof setTimeout> | undefined;
  private inFlight: Promise<boolean> | null = null;
  // Each new filter starts a new list; answers for an older one are dropped.
  private generation = 0;
  private destroyed = false;

  constructor() {
    this.restored = this.state.isFresh();
    if (!this.restored) {
      this.state.clear();
    }

    afterNextRender(() => {
      const grid = this.grid().nativeElement;
      if (this.restored) {
        restoreScroll(grid);
      } else {
        forgetScroll();
      }
      this.stopTracking = trackScroll(grid);
    });

    void this.loadStats();
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.generation++;
    clearTimeout(this.filterTimer);
    this.stopTracking?.();
  }

  /** For the infinite scroll: false when there was nothing more to load. */
  protected readonly loadMore = async (): Promise<boolean> => {
    // One page at a time: two loads at once would both ask for the same page.
    while (this.inFlight) {
      await this.inFlight;
    }
    if (!this.state.hasMore() || this.error() !== null || this.destroyed) {
      return false;
    }
    this.inFlight = this.loadNextPage().finally(() => (this.inFlight = null));
    return this.inFlight;
  };

  protected async retry(): Promise<void> {
    this.error.set(null);
    await this.loadMore();
  }

  protected onNameInput(event: Event): void {
    this.state.name.set((event.target as HTMLInputElement).value);
    clearTimeout(this.filterTimer);
    // Typing starts a new list soon; answers for the current one no longer matter.
    this.filterTimer = setTimeout(() => void this.reload(), FILTER_DELAY_MS);
  }

  protected onWithoutPhotoChanged(event: Event): void {
    this.state.withoutPhotoOnly.set((event.target as HTMLInputElement).checked);
    void this.reload();
  }

  protected onCountryChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.state.country.set(value === '' ? null : value);
    void this.reload();
  }

  protected onSortChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value as ItemSort;
    this.state.sort.set(['Newest', 'Oldest', 'Name'].includes(value) ? value : 'Newest');
    void this.reload();
  }

  protected countryLabel(count: CountryCount): string {
    const name = count.code === null ? this.i18n.t('collection.countryNotSet') : (CountryList.name(count.code, this.i18n.language()) ?? count.code);
    return this.i18n.t('collection.countryOption', { name, number: this.i18n.number(count.count) });
  }

  private async loadStats(): Promise<void> {
    try {
      const stats = await this.api.getStats();
      this.stats.set(stats);
      this.state.stats.set(stats);
      const countries = await this.api.listCountries();
      this.state.countries.set(countries);
      // A country without items any more would filter to nothing.
      const country = this.state.country();
      if (country !== null && !countries.some((c) => (c.code ?? NO_COUNTRY) === country)) {
        this.state.country.set(null);
        this.state.clear();
        this.restored = false;
      }
    } catch (e) {
      // The list shows the error, if the server is really gone.
      if (!(e instanceof ApiError)) {
        throw e;
      }
    }
  }

  private async loadNextPage(): Promise<boolean> {
    const generation = this.generation;
    this.loading.set(true);
    try {
      const page = await this.api.listItems({
        name: this.state.name(),
        withoutPhotoOnly: this.state.withoutPhotoOnly(),
        sort: this.state.sort(),
        page: this.state.loadedPages() + 1,
        country: this.state.country(),
      });
      if (generation !== this.generation) {
        return false;
      }

      // Items added meanwhile shift the pages; skip any already shown.
      const shown = new Set(this.state.items().map((i) => i.id));
      const items = [...this.state.items(), ...page.items.filter((i) => !shown.has(i.id))];
      this.state.items.set(items);
      this.state.total.set(page.items.length === 0 ? items.length : page.total);
      this.state.loadedPages.update((n) => n + 1);
      this.state.loadedAt = Date.now();
      return page.items.length > 0;
    } catch (e) {
      if (!(e instanceof ApiError)) {
        throw e;
      }
      if (generation === this.generation) {
        this.error.set(e.detail);
      }
      return false;
    } finally {
      if (generation === this.generation) {
        this.loading.set(false);
      }
    }
  }

  /** Starts the list again for a changed filter or sort. */
  private async reload(): Promise<void> {
    clearTimeout(this.filterTimer);
    this.generation++;
    this.inFlight = null;
    this.error.set(null);
    this.loading.set(false);
    this.state.clear();
    toTop();
    await this.loadMore();
  }
}
