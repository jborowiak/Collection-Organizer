import { Routes } from '@angular/router';
import { Authentication } from './pages/authentication';
import { Home } from './pages/home';
import { NotFound } from './pages/not-found';
import { SignInPage } from './pages/sign-in-page';

/** Every page needs a signed-in user (FR-50), except those with `data: { public: true }`. */
export const routes: Routes = [
  { path: '', component: Home, title: 'Sugar Bags' },
  { path: 'sign-in', component: SignInPage, title: 'Sign in', data: { public: true } },
  { path: 'authentication/login-callback', component: Authentication, data: { public: true, action: 'login' } },
  { path: 'authentication/logout-callback', component: Authentication, data: { public: true, action: 'logout' } },
  { path: '**', component: NotFound, title: 'Not found · Sugar Bags' },
];
