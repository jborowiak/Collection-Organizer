import { Signal } from '@angular/core';

/** "pending" while the sign-in state is not known yet, e.g. while returning from the sign-in page. */
export type SignInState = 'pending' | 'signedIn' | 'signedOut';

/**
 * Signing in and out (architecture §3.1). The web app does it with MSAL in the browser; the
 * development switch with one fixed local user. A native app later would add its own.
 */
export abstract class AccountService {
  abstract readonly state: Signal<SignInState>;

  /** The signed-in user's name, for the "Sign out" button's tooltip. */
  abstract readonly userName: Signal<string | null>;

  /** Starts signing in and returns to the current page afterwards. */
  abstract signIn(): void;

  /**
   * Starts signing in without being asked to, for a user the identity provider may still
   * remember. Not after a sign-out, nor again and again if it does not work.
   * @returns True when signing in started.
   */
  abstract trySignInAutomatically(): boolean;

  abstract signOut(): void;
}
