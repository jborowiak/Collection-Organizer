import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiClient } from '../api/api-client';
import { ApiError } from '../api/api-error';
import { CollectionStats } from '../api/models';
import { formatNumber, formatPercent } from '../format';
import { Message } from '../i18n/message';
import { TPipe } from '../i18n/t.pipe';
import { ErrorMessage } from '../shared/error-message';
import { LoadingIndicator } from '../shared/loading-indicator';

@Component({
  selector: 'app-home',
  imports: [RouterLink, ErrorMessage, LoadingIndicator, TPipe],
  template: `
    <h1>{{ 'home.title' | t }}</h1>

    @if (error(); as error) {
      <app-error-message [message]="error" [retryable]="true" (retry)="load()" />
    } @else if (stats(); as stats) {
      @if (stats.itemCount === 0) {
        <p class="lead">{{ 'home.empty' | t }}</p>
        <a class="btn btn-primary btn-lg" routerLink="/add">{{ 'nav.add' | t }}</a>
      } @else {
        <section class="stats" [attr.aria-label]="'home.summary' | t">
          <div class="stat">
            <span class="value">{{ formatNumber(stats.itemCount) }}</span>
            <span class="label">{{ 'home.bags' | t: { count: stats.itemCount } }}</span>
          </div>
          <div class="stat">
            <span class="value">{{ formatPercent(stats.shareWithPhotos) }}</span>
            <span class="label">{{ 'home.withPhoto' | t: { number: formatNumber(stats.itemsWithPhotos) } }}</span>
          </div>
        </section>

        <div class="progress coverage" role="progressbar" [attr.aria-label]="'common.itemsWithPhoto' | t"
             [attr.aria-valuenow]="percent()" aria-valuemin="0" aria-valuemax="100">
          <div class="progress-bar" [style.width.%]="percent()"></div>
        </div>

        <div class="actions">
          <a class="btn btn-primary btn-lg" routerLink="/add">{{ 'nav.add' | t }}</a>
          <a class="btn btn-outline-primary btn-lg" routerLink="/collection">{{ 'home.browse' | t }}</a>
        </div>
      }
    } @else {
      <app-loading-indicator text="home.loading" />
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
  protected readonly error = signal<Message | null>(null);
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
      this.error.set(e.detail);
    }
  }
}
