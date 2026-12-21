import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  Injector,
  signal,
} from '@angular/core';
import { ActivatedRouteSnapshot, NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { toTop } from './collection/scroll-position';
import { LanguageSwitcher } from './i18n/language-switcher';
import { TPipe } from './i18n/t.pipe';
import { AccountService } from './identity/account.service';
import { SignInFlags } from './identity/sign-in-flags';
import { NavLinks } from './layout/nav-links';
import { PageError } from './layout/page-error';
import { ErrorMessage } from './shared/error-message';
import { LoadingIndicator } from './shared/loading-indicator';
import { SignInPrompt } from './shared/sign-in-prompt';

/**
 * The app's root: the layout (app bar, page, bottom navigation) around the router. Pages need a
 * signed-in user (FR-50) unless their route has `data: { public: true }` (the sign-in pages).
 */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, NavLinks, ErrorMessage, LanguageSwitcher, LoadingIndicator, SignInPrompt, TPipe],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly account = inject(AccountService);
  protected readonly pageError = inject(PageError);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);

  private readonly publicPage = signal(false);

  protected readonly signedIn = computed(() => this.account.state() === 'signedIn');

  /** What the main area shows: the page, "Signing in…", or the sign-in prompt. */
  protected readonly view = computed(() => {
    if (this.publicPage() || this.signedIn()) {
      return 'page';
    }
    return this.account.state() === 'pending' ? 'signing-in' : 'sign-in';
  });

  constructor() {
    // Remembers that someone has signed in here, so that the boot script starts the app instead of
    // showing the landing page (architecture §4.1). Signing out removes it.
    const flags = inject(SignInFlags);
    effect(() => {
      if (this.signedIn()) {
        flags.rememberSignedIn();
      }
    });

    const subscription = this.router.events.subscribe((event) => {
      if (event instanceof NavigationEnd) {
        // A new page starts at the top, as in the Blazor app; the collection page then restores
        // its own place (collection/scroll-position.ts).
        toTop();
        this.publicPage.set(isPublic(this.router.routerState.snapshot.root));
        this.pageError.failed.set(false);
        afterNextRender(() => focusHeading(), { injector: this.injector });
      }
    });
    inject(DestroyRef).onDestroy(() => subscription.unsubscribe());
  }

  protected recover(): void {
    this.pageError.failed.set(false);
  }
}

function isPublic(route: ActivatedRouteSnapshot): boolean {
  let current: ActivatedRouteSnapshot | null = route;
  while (current) {
    if (current.data['public'] === true) {
      return true;
    }
    current = current.firstChild;
  }
  return false;
}

/** Moves the focus to the page's heading after navigating, for screen readers (as Blazor's FocusOnNavigate). */
function focusHeading(): void {
  const heading = document.querySelector<HTMLElement>('main h1');
  if (heading) {
    if (!heading.hasAttribute('tabindex')) {
      heading.tabIndex = -1;
    }
    heading.focus({ preventScroll: true });
  }
}
