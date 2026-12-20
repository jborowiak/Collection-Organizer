import { provideHttpClient, withFetch, withInterceptorsFromDi } from '@angular/common/http';
import {
  ApplicationConfig,
  ErrorHandler,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideRouter } from '@angular/router';
import { environment } from '../environments/environment';
import { API_ADDRESS, apiAddress } from './api/api-client';
import { routes } from './app.routes';
import { AccountService } from './identity/account.service';
import { DevelopmentAccountService } from './identity/development-account.service';
import { PageErrorHandler } from './layout/page-error';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZonelessChangeDetection(),
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useClass: PageErrorHandler },
    provideRouter(routes),
    provideHttpClient(withFetch(), withInterceptorsFromDi()),
    { provide: API_ADDRESS, useValue: apiAddress(environment.apiBaseUrl, location.origin) },
    { provide: AccountService, useClass: DevelopmentAccountService },
  ],
};
