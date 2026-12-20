// The browser-storage flags of signing in (architecture §3.1, §4.1). The names are the Blazor app's,
// so that a browser keeps its state when the app changes.

/** In localStorage: someone has signed in here, so the boot script starts the app instead of the landing page. */
export const SIGNED_IN_KEY = 'sugarbags.signedIn';

/** In localStorage, so every tab knows, also after the browser was closed: "Sign out" was pressed. */
export const SIGNED_OUT_KEY = 'sugarbags.signedOut';

/** In sessionStorage, which lasts as long as the tab, also across the redirects: automatic sign-in was tried. */
export const AUTO_SIGN_IN_TRIED_KEY = 'sugarbags.autoSignInTried';

/** The rules for signing in by itself and after sign-out, apart from MSAL, so they can be tested. */
export class SignInFlags {
  constructor(
    private readonly local: Storage,
    private readonly session: Storage,
  ) {}

  /** Once per tab, and not after "Sign out": after a sign-in that failed or was left with "back", the user decides. */
  claimAutomaticSignIn(): boolean {
    if (this.local.getItem(SIGNED_OUT_KEY) !== null || this.session.getItem(AUTO_SIGN_IN_TRIED_KEY) !== null) {
      return false;
    }
    this.session.setItem(AUTO_SIGN_IN_TRIED_KEY, 'true');
    return true;
  }

  /** "Sign in" was pressed. */
  signingIn(): void {
    this.local.removeItem(SIGNED_OUT_KEY);
  }

  /** "Sign out" was pressed; guests see the landing page again. */
  signingOut(): void {
    this.local.setItem(SIGNED_OUT_KEY, 'true');
    this.local.removeItem(SIGNED_IN_KEY);
  }

  /** Signed out in this or another tab. */
  get signedOut(): boolean {
    return this.local.getItem(SIGNED_OUT_KEY) !== null;
  }

  /** A user is signed in; remembered for the boot script. */
  rememberSignedIn(): void {
    this.local.setItem(SIGNED_IN_KEY, 'true');
  }
}
