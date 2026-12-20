import { Environment } from './environment-type';
import { development } from './environment-base';

/**
 * `npm run start:dev-user`: the local API with `Auth:UseDevelopmentUser` on; no sign-in.
 * Refused by the API outside development, so it cannot work against the deployed app.
 */
export const environment: Environment = {
  ...development,
  useDevelopmentUser: true,
};
