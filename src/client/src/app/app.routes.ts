import { Routes } from '@angular/router';
import { Home } from './pages/home';
import { NotFound } from './pages/not-found';

/** Every page needs a signed-in user (FR-50), except those with `data: { public: true }`. */
export const routes: Routes = [
  { path: '', component: Home, title: 'Sugar Bags' },
  { path: '**', component: NotFound, title: 'Not found · Sugar Bags' },
];
