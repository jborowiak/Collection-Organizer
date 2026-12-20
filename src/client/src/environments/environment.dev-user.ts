import { Environment } from './environment-type';
import { environment as development } from './environment.development';

/**
 * `npm run start:dev-user`: the local API with `Auth:UseDevelopmentUser` on; no sign-in.
 * Refused by the API outside development, so it cannot work against the deployed app.
 */
export const environment: Environment = {
  ...development,
  useDevelopmentUser: true,
};
