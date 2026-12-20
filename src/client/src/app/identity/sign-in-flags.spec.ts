import { SIGNED_IN_KEY, SIGNED_OUT_KEY, SignInFlags } from './sign-in-flags';

class MemoryStorage implements Storage {
  private readonly items = new Map<string, string>();
  get length(): number {
    return this.items.size;
  }
  clear(): void {
    this.items.clear();
  }
  getItem(key: string): string | null {
    return this.items.get(key) ?? null;
  }
  key(index: number): string | null {
    return [...this.items.keys()][index] ?? null;
  }
  removeItem(key: string): void {
    this.items.delete(key);
  }
  setItem(key: string, value: string): void {
    this.items.set(key, value);
  }
}

describe('SignInFlags', () => {
  let local: MemoryStorage;
  let session: MemoryStorage;
  let flags: SignInFlags;

  beforeEach(() => {
    local = new MemoryStorage();
    session = new MemoryStorage();
    flags = new SignInFlags(local, session);
  });

  it('signs in automatically once per tab', () => {
    expect(flags.claimAutomaticSignIn()).toBe(true);
    expect(flags.claimAutomaticSignIn()).toBe(false);

    // A new tab has its own session storage.
    expect(new SignInFlags(local, new MemoryStorage()).claimAutomaticSignIn()).toBe(true);
  });

  it('does not sign in automatically after "Sign out" until "Sign in" is pressed', () => {
    flags.signingOut();
    expect(new SignInFlags(local, new MemoryStorage()).claimAutomaticSignIn()).toBe(false);
    expect(flags.signedOut).toBe(true);

    flags.signingIn();
    expect(flags.signedOut).toBe(false);
    expect(new SignInFlags(local, new MemoryStorage()).claimAutomaticSignIn()).toBe(true);
  });

  it('remembers a signed-in user for the landing page and forgets it on sign-out', () => {
    flags.rememberSignedIn();
    expect(local.getItem(SIGNED_IN_KEY)).toBe('true');

    flags.signingOut();
    expect(local.getItem(SIGNED_IN_KEY)).toBeNull();
    expect(local.getItem(SIGNED_OUT_KEY)).toBe('true');
  });
});
