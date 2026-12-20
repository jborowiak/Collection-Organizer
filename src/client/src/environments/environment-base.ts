import { Environment } from './environment-type';

/**
 * The published app's settings, which the other configurations start from. Non-secret values
 * only; they were in the Blazor app's wwwroot/appsettings.json and appsettings.Production.json.
 * (Not in environment.ts itself: angular.json replaces that file, also where it is imported.)
 */
export const production: Environment = {
  apiBaseUrl: 'https://sugarbags-api.lemonmeadow-e264782c.germanywestcentral.azurecontainerapps.io',
  useDevelopmentUser: false,
  auth: {
    authority: 'https://sugarbags.ciamlogin.com/6da674f6-1fef-4b33-be68-3a3d5e41af50',
    clientId: 'f657ece8-f2e7-4585-9d62-0c4545cc643b',
    apiScope: 'api://6b9f08e4-e64d-4df0-a07a-7d80baff9f40/access_as_user',
    domainHint: 'Google',
  },
};

/** `npm start`: the local API, signing in with the real tenant. */
export const development: Environment = {
  ...production,
  apiBaseUrl: 'https://localhost:7200',
};
