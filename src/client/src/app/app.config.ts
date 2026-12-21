import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  ErrorHandler,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideRouter, TitleStrategy, withComponentInputBinding } from '@angular/router';
import { provideServiceWorker } from '@angular/service-worker';
import { environment } from '../environments/environment';
import { API_ADDRESS, apiAddress } from './api/api-client';
import { routes } from './app.routes';
import { I18n, provideI18n } from './i18n/i18n';
import { TranslatedTitle } from './i18n/translated-title';
import { AccountService } from './identity/account.service';
import { apiTokenInterceptor } from './identity/api-token.interceptor';
import { DevelopmentAccountService } from './identity/development-account.service';
import { MsalAccountService } from './identity/msal-account.service';
import { SignInFlags } from './identity/sign-in-flags';
import { PageErrorHandler } from './layout/page-error';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZonelessChangeDetection(),
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useClass: PageErrorHandler },
    provideRouter(routes, withComponentInputBinding()),
    { provide: TitleStrategy, useExisting: TranslatedTitle },
    provideHttpClient(withFetch(), withInterceptors([apiTokenInterceptor])),
    { provide: API_ADDRESS, useValue: apiAddress(environment.apiBaseUrl, location.origin) },
    { provide: SignInFlags, useFactory: () => new SignInFlags(localStorage, sessionStorage) },
    // The development switch goes with the API's "Auth:UseDevelopmentUser".
    {
      provide: AccountService,
      useClass: environment.useDevelopmentUser ? DevelopmentAccountService : MsalAccountService,
    },
    provideI18n(),
    // The texts of the language to start with, before the first page is drawn.
    provideAppInitializer(() => inject(I18n).start()),
    // Before the router starts, so that a sign-in returning from Entra is completed first.
    provideAppInitializer(() => {
      const account = inject(AccountService);
      return account instanceof MsalAccountService ? account.start() : undefined;
    }),
    // Installable and quick to start (§8.3). Only the app's files are kept; API answers and photos
    // never are. Not in development, where it would hide changes.
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
  ],
};
