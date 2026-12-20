import { Component, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AccountService } from '../identity/account.service';
import { MsalAccountService } from '../identity/msal-account.service';

/**
 * The addresses Entra sends the browser back to after signing in and out. The sign-in itself is
 * completed before the router starts (MsalAccountService.start); this page goes on to where the
 * user was, or tells why it failed.
 */
@Component({
  selector: 'app-authentication',
  imports: [RouterLink],
  template: `
    @if (error) {
      <h1>Sign-in did not work</h1>
      <p>{{ error }}</p>
      <a class="btn btn-primary btn-lg" routerLink="/">Try again</a>
    } @else {
      <p role="status">Signing in…</p>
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
