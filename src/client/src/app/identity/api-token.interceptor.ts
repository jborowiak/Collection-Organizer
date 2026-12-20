import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { from, switchMap, throwError } from 'rxjs';
import { API_ADDRESS } from '../api/api-client';
import { AccountService } from './account.service';
import { MsalAccountService } from './msal-account.service';

/**
 * Adds the signed-in user's access token to API requests, and to nothing else. When there is none
 * to be had without the user (the sign-in has expired), the user is sent to sign in and the
 * request fails as unauthorized.
 */
export const apiTokenInterceptor: HttpInterceptorFn = (request, next) => {
  const account = inject(AccountService);
  const apiAddress = inject(API_ADDRESS);
  if (!(account instanceof MsalAccountService) || !request.url.startsWith(apiAddress)) {
    return next(request);
  }

  return from(account.accessToken()).pipe(
    switchMap((token) =>
      token === null
        ? throwError(() => new HttpErrorResponse({ status: 401, statusText: 'Unauthorized', url: request.url }))
        : next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })),
    ),
  );
};
