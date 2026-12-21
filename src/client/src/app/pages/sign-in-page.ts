import { Component, effect, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AccountService } from '../identity/account.service';
import { LoadingIndicator } from '../shared/loading-indicator';

/**
 * Where the landing page's "Sign in" leads (architecture §4.1): it starts the app and signs in,
 * then opens the collection. Signing in returns here, and a signed-in user goes straight on.
 */
@Component({
  selector: 'app-sign-in-page',
  imports: [LoadingIndicator],
  template: `<app-loading-indicator text="app.signingIn" />`,
  styles: `
    :host {
      display: contents;
    }
  `,
})
export class SignInPage {
  private started = false;

  constructor() {
    const account = inject(AccountService);
    const router = inject(Router);
    effect(() => {
      const state = account.state();
      if (state === 'pending' || this.started) {
        return;
      }
      this.started = true;
      if (state === 'signedIn') {
        void router.navigateByUrl('/', { replaceUrl: true });
      } else {
        account.signIn();
      }
    });
  }
}
