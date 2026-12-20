import { Routes, UrlMatchResult, UrlSegment } from '@angular/router';
import { AddItem } from './pages/add-item';
import { Authentication } from './pages/authentication';
import { Collection } from './pages/collection';
import { Home } from './pages/home';
import { ItemDetail } from './pages/item-detail';
import { NotFound } from './pages/not-found';
import { People } from './pages/people';
import { SignInPage } from './pages/sign-in-page';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** `items/<id>` where the id is a GUID, as Blazor's `{Id:guid}`; anything else is not found. */
export function itemMatcher(segments: UrlSegment[]): UrlMatchResult | null {
  return segments.length === 2 && segments[0].path === 'items' && GUID.test(segments[1].path)
    ? { consumed: segments, posParams: { id: segments[1] } }
    : null;
}

/** Every page needs a signed-in user (FR-50), except those with `data: { public: true }`. */
export const routes: Routes = [
  { path: '', component: Home, title: 'Sugar Bags' },
  { path: 'collection', component: Collection, title: 'Collection · Sugar Bags' },
  { path: 'add', component: AddItem, title: 'Add item · Sugar Bags' },
  { matcher: itemMatcher, component: ItemDetail },
  { path: 'people', component: People, title: 'People · Sugar Bags' },
  { path: 'sign-in', component: SignInPage, title: 'Sign in', data: { public: true } },
  { path: 'authentication/login-callback', component: Authentication, data: { public: true, action: 'login' } },
  { path: 'authentication/logout-callback', component: Authentication, data: { public: true, action: 'logout' } },
  { path: '**', component: NotFound, title: 'Not found · Sugar Bags' },
];
