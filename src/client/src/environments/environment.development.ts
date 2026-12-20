import { Environment } from './environment-type';
import { environment as production } from './environment';

/** `npm start`: the local API, signing in with the real tenant. */
export const environment: Environment = {
  ...production,
  apiBaseUrl: 'https://localhost:7200',
};
