import { Injectable, signal } from '@angular/core';
import { AccountService } from './account.service';

/** No sign-in: matches the API's development switch, which runs everything as one local user. */
@Injectable()
export class DevelopmentAccountService extends AccountService {
  readonly state = signal('signedIn' as const).asReadonly();
  readonly userName = signal('Development user').asReadonly();

  signIn(): void {
    // Always signed in.
  }

  trySignInAutomatically(): boolean {
    return false;
  }

  signOut(): void {
    // Cannot sign out.
  }
}
