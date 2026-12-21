import { Component, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TPipe } from '../i18n/t.pipe';
import { AccountService } from '../identity/account.service';
import { MsalAccountService } from '../identity/msal-account.service';

/**
 * The addresses Entra sends the browser back to after signing in and out. The sign-in itself is
 * completed before the router starts (MsalAccountService.start); this page goes on to where the
 * user was, or tells why it failed.
 */
@Component({
  selector: 'app-authentication',
  imports: [RouterLink, TPipe],
  template: `
    @if (error) {
      <h1>{{ 'signIn.failed' | t }}</h1>
      <p>{{ error }}</p>
      <a class="btn btn-primary btn-lg" routerLink="/">{{ 'common.tryAgain' | t }}</a>
    } @else {
      <p role="status">{{ 'app.signingIn' | t }}</p>
    }
  `,
  styles: `
    :host {
      display: contents;
    }
  `,
})
export class Authentication {
  protected readonly error: string | null;

  constructor() {
    const account = inject(AccountService);
    const msal = account instanceof MsalAccountService ? account : null;
    this.error = msal?.redirectError ?? null;

    if (inject(ActivatedRoute).snapshot.data['action'] === 'logout') {
      // Signed out: load the page again, so that the boot script shows the landing page.
      location.replace('/');
      return;
    }
    if (!this.error) {
      const returnUrl = msal?.returnUrl ?? '/';
      if (msal) {
        msal.returnUrl = null;
      }
      void inject(Router).navigateByUrl(returnUrl, { replaceUrl: true });
    }
  }
}
