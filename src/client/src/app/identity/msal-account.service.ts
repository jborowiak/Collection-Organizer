import { inject, Injectable, signal } from '@angular/core';
import {
  AccountInfo,
  BrowserAuthError,
  BrowserCacheLocation,
  PublicClientApplication,
  RedirectRequest,
} from '@azure/msal-browser';
import { environment } from '../../environments/environment';
import { AccountService, SignInState } from './account.service';
import { SignInFlags } from './sign-in-flags';

/** Where Entra sends the browser back to; registered as SPA redirect URIs of the web app. */
export const LOGIN_CALLBACK_PATH = '/authentication/login-callback';
export const LOGOUT_CALLBACK_PATH = '/authentication/logout-callback';

/**
 * Sign-in in the browser with MSAL, against the Entra external tenant (architecture §3.1):
 * authorization code flow with PKCE by redirect (popups are unreliable in an installed app on a
 * phone), kept in localStorage so that it survives closing the tab.
 */
@Injectable()
export class MsalAccountService extends AccountService {
  private readonly flags = inject(SignInFlags);
  private readonly settings = environment.auth;
  private readonly msal = new PublicClientApplication({
    auth: {
      clientId: this.settings.clientId,
      authority: this.settings.authority,
      knownAuthorities: [new URL(this.settings.authority).host],
      redirectUri: location.origin + LOGIN_CALLBACK_PATH,
      postLogoutRedirectUri: location.origin + LOGOUT_CALLBACK_PATH,
    },
    cache: { cacheLocation: BrowserCacheLocation.LocalStorage },
  });

  private readonly stateSignal = signal<SignInState>('pending');
  private readonly userNameSignal = signal<string | null>(null);

  readonly state = this.stateSignal.asReadonly();
  readonly userName = this.userNameSignal.asReadonly();

  /** After returning from Entra: where to go on, or why signing in failed. */
  returnUrl: string | null = null;
  redirectError: string | null = null;

  /**
   * Runs before the router starts: completes a sign-in that returns from Entra, then finds out
   * whether a user is signed in by getting an access token for the API without the user.
   */
  async start(): Promise<void> {
    await this.msal.initialize();
    try {
      const result = await this.msal.handleRedirectPromise({ navigateToLoginRequestUrl: false });
      if (result) {
        this.msal.setActiveAccount(result.account);
        this.returnUrl = result.state && result.state.startsWith('/') ? result.state : '/';
      }
    } catch (e) {
      this.redirectError = e instanceof Error ? e.message : String(e);
    }

    const account = this.account();
    if (!account) {
      this.stateSignal.set('signedOut');
      return;
    }
    try {
      await this.msal.acquireTokenSilent({ scopes: [this.settings.apiScope], account });
      this.userNameSignal.set(account.name ?? account.username);
      this.stateSignal.set('signedIn');
    } catch {
      // The sign-in has expired (Microsoft keeps it for 24 hours): the user signs in again.
      this.stateSignal.set('signedOut');
    }
  }

  signIn(): void {
    this.flags.signingIn();
    this.redirectToSignIn();
  }

  trySignInAutomatically(): boolean {
    if (!this.flags.claimAutomaticSignIn()) {
      return false;
    }
    this.redirectToSignIn();
    return true;
  }

  signOut(): void {
    this.flags.signingOut();
    void this.msal.logoutRedirect({ account: this.account() }).catch(ignoreInteractionInProgress);
  }

  /** An access token for the API, or null when one can only be had with the user (then it signs in again). */
  async accessToken(): Promise<string | null> {
    const account = this.account();
    if (account) {
      try {
        return (await this.msal.acquireTokenSilent({ scopes: [this.settings.apiScope], account })).accessToken;
      } catch {
        // Falls through to signing in again.
      }
    }
    this.signInAgain();
    return null;
  }

  /** For a signed-in page that can no longer get an access token without the user (the sign-in has expired). */
  private signInAgain(): void {
    if (this.flags.signedOut) {
      // Signed out in another tab: show the sign-in page instead of signing in again.
      location.assign('/');
      return;
    }
    this.redirectToSignIn();
  }

  private redirectToSignIn(): void {
    const request: RedirectRequest = {
      scopes: [this.settings.apiScope],
      // The page to return to; read back in start().
      state: location.pathname + location.search,
    };
    if (this.settings.domainHint.trim() !== '') {
      request.domainHint = this.settings.domainHint;
    }
    void this.msal.loginRedirect(request).catch(ignoreInteractionInProgress);
  }

  private account(): AccountInfo | null {
    const active = this.msal.getActiveAccount();
    if (active) {
      return active;
    }
    const [first] = this.msal.getAllAccounts();
    if (first) {
      this.msal.setActiveAccount(first);
    }
    return first ?? null;
  }
}

/** A second redirect while one is starting (e.g. two API calls at once) is not an error. */
function ignoreInteractionInProgress(e: unknown): void {
  if (!(e instanceof BrowserAuthError && e.errorCode === 'interaction_in_progress')) {
    throw e;
  }
}
