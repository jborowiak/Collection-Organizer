import { Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TPipe } from '../i18n/t.pipe';

/** The main destinations; the shell shows them in the app bar or at the bottom, depending on the screen width. */
@Component({
  selector: 'app-nav-links',
  imports: [RouterLink, RouterLinkActive, TPipe],
  template: `
    <nav class="nav-links" [class]="cssClass()" [attr.aria-label]="'nav.main' | t">
      <a routerLink="/collection" routerLinkActive="active" class="nav-item">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z" /></svg>
        <span>{{ 'nav.collection' | t }}</span>
      </a>
      <a routerLink="/add" routerLinkActive="active" class="nav-item">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M11 4h2v7h7v2h-7v7h-2v-7H4v-2h7z" /></svg>
        <span>{{ 'nav.add' | t }}</span>
      </a>
      <a routerLink="/people" routerLinkActive="active" class="nav-item">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4a4 4 0 1 1 0 8 4 4 0 0 1 0-8zm0 10c4.4 0 8 2.2 8 5v1H4v-1c0-2.8 3.6-5 8-5z" /></svg>
        <span>{{ 'nav.people' | t }}</span>
      </a>
    </nav>
  `,
  styles: `
    :host {
      display: contents;
    }

    .nav-links {
      display: flex;
    }

    .nav-links .nav-item {
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 0.4rem;
      text-decoration: none;
      color: inherit;
    }

    .nav-links svg {
      width: 1.5rem;
      height: 1.5rem;
      fill: currentColor;
    }

    /* Phone: a bar at the bottom with large targets. */
    .nav-bottom {
      position: fixed;
      bottom: 0;
      left: 0;
      right: 0;
      z-index: 10;
      padding-bottom: env(safe-area-inset-bottom);
      background: #fff;
      border-top: 1px solid var(--sb-border);
      color: var(--sb-muted);
    }

    .nav-bottom .nav-item {
      flex: 1;
      flex-direction: column;
      gap: 0.1rem;
      min-height: 4rem;
      font-size: 0.8rem;
    }

    .nav-bottom .nav-item.active {
      color: var(--sb-primary);
      font-weight: 600;
    }

    .nav-top {
      display: none;
      gap: 0.5rem;
    }

    .nav-top .nav-item {
      padding: 0.4rem 0.8rem;
      border-radius: 0.4rem;
      color: rgba(255, 255, 255, 0.85);
    }

    .nav-top .nav-item:hover,
    .nav-top .nav-item.active {
      color: #fff;
      background: rgba(255, 255, 255, 0.15);
    }

    @media (min-width: 768px) {
      .nav-bottom {
        display: none;
      }

      .nav-top {
        display: flex;
      }
    }
  `,
})
export class NavLinks {
  /** "nav-top" or "nav-bottom". */
  readonly cssClass = input.required<'nav-top' | 'nav-bottom'>();
}
