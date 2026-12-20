import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiClient } from '../api/api-client';
import { ApiError } from '../api/api-error';
import { CollectionStats } from '../api/models';
import { formatNumber, formatPercent } from '../format';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';

@Component({
  selector: 'app-home',
  imports: [RouterLink, ErrorMessage, LoadingIndicator],
  template: `
    <h1>Your collection</h1>

    @if (error(); as error) {
      <app-error-message [message]="error" [retryable]="true" (retry)="load()" />
    } @else if (stats(); as stats) {
      @if (stats.itemCount === 0) {
        <p class="lead">Your collection is empty. Add your first sugar bag.</p>
        <a class="btn btn-primary btn-lg" routerLink="/add">Add item</a>
      } @else {
        <section class="stats" aria-label="Collection summary">
          <div class="stat">
            <span class="value">{{ formatNumber(stats.itemCount) }}</span>
            <span class="label">{{ stats.itemCount === 1 ? 'sugar bag' : 'sugar bags' }}</span>
          </div>
          <div class="stat">
            <span class="value">{{ formatPercent(stats.shareWithPhotos) }}</span>
            <span class="label">with a photo ({{ formatNumber(stats.itemsWithPhotos) }})</span>
          </div>
        </section>

        <div class="progress coverage" role="progressbar" aria-label="Items with a photo"
             [attr.aria-valuenow]="percent()" aria-valuemin="0" aria-valuemax="100">
          <div class="progress-bar" [style.width.%]="percent()"></div>
        </div>

        <div class="actions">
          <a class="btn btn-primary btn-lg" routerLink="/add">Add item</a>
          <a class="btn btn-outline-primary btn-lg" routerLink="/collection">Browse collection</a>
        </div>
      }
    } @else {
      <app-loading-indicator text="Loading your collection…" />
    }
  `,
  styles: `
    :host {
      display: contents;
    }

    .stats {
      display: grid;
      grid-template-columns: repeat(2, 1fr);
      gap: 0.75rem;
      margin: 1rem 0 0.75rem;
    }

    .stat {
      display: flex;
      flex-direction: column;
      padding: 1rem;
      border: 1px solid var(--sb-border);
      border-radius: 0.75rem;
      background: #fff;
    }

    .value {
      font-size: 2rem;
      font-weight: 700;
      line-height: 1.1;
      color: var(--sb-primary);
    }

    .label {
      color: var(--sb-muted);
    }

    .coverage {
      height: 0.6rem;
      margin-bottom: 1.5rem;
    }

    .actions {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }

    @media (min-width: 576px) {
      .actions {
        flex-direction: row;
      }
    }
  `,
})
export class Home {
  private readonly api = inject(ApiClient);

  protected readonly stats = signal<CollectionStats | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly percent = computed(() => Math.round((this.stats()?.shareWithPhotos ?? 0) * 100));
  protected readonly formatNumber = formatNumber;
  protected readonly formatPercent = formatPercent;

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.error.set(null);
    this.stats.set(null);
    try {
      this.stats.set(await this.api.getStats());
    } catch (e) {
      if (!(e instanceof ApiError)) {
        throw e;
      }
      this.error.set(e.message);
    }
  }
}
