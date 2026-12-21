import { afterNextRender, Component, inject, signal } from '@angular/core';
import { TPipe } from '../i18n/t.pipe';
import { AccountService } from '../identity/account.service';

/** Shown instead of a page to a user who is not signed in; tries signing in automatically once. */
@Component({
  selector: 'app-sign-in-prompt',
  imports: [TPipe],
  template: `
    <section class="sign-in">
      <img src="logo.svg" alt="" width="96" height="96" />
      <h1>Sugar Bags</h1>
      @if (signingIn()) {
        <p role="status">{{ 'app.signingIn' | t }}</p>
      } @else {
        <p>{{ 'signIn.private' | t }}</p>
      }
      <!-- Stays available, in case the automatic sign-in gets stuck. -->
      <button type="button" class="btn btn-primary btn-lg" (click)="account.signIn()">{{ 'signIn.button' | t }}</button>
    </section>
  `,
  styles: `
    :host {
      display: contents;
    }

    .sign-in {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.75rem;
      padding-top: 3rem;
      text-align: center;
    }

    .sign-in img {
      padding: 0.5rem;
      border-radius: 1.5rem;
      background: var(--sb-primary);
    }

    .sign-in .btn {
      width: 100%;
      max-width: 20rem;
    }
  `,
})
export class SignInPrompt {
  protected readonly account = inject(AccountService);
  protected readonly signingIn = signal(false);

  constructor() {
    afterNextRender(() => {
      if (this.account.trySignInAutomatically()) {
        this.signingIn.set(true);
      }
    });
  }
}
