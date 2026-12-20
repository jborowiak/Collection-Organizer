/** The app's settings; each build configuration has its own file (angular.json, fileReplacements). */
export interface Environment {
  /** Where the API is, without a trailing "/"; empty means the web app's own origin. */
  apiBaseUrl: string;

  /**
   * No sign-in: matches the API's development switch `Auth:UseDevelopmentUser`, which runs
   * everything as one local user. Only the "dev-user" configuration sets it.
   */
  useDevelopmentUser: boolean;

  /** Sign-in with the Entra external tenant (architecture §3.1). */
  auth: {
    authority: string;
    clientId: string;
    apiScope: string;
    /** Sends the user straight to this identity provider, e.g. "Google"; empty to let the tenant ask. */
    domainHint: string;
  };
}
