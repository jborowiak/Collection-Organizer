import { defineConfig, devices } from '@playwright/test';

/**
 * Screen tests (docs/05-angular-migration-plan.md, NG7). They need the local API in
 * development-user mode on https://localhost:7200 (README, "Screen tests"); the app is started
 * here with `npm run start:dev-user`, or an already running one is used. The tests make their own
 * items and delete them again.
 */
export default defineConfig({
  testDir: './e2e',
  // One at a time: they share the local database, and a photo check keeps the API busy.
  workers: 1,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  reporter: 'list',
  use: {
    baseURL: 'https://localhost:7100',
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'], locale: 'en-US' } },
    { name: 'phone', use: { ...devices['Pixel 7'], locale: 'en-US' } },
    // The same tests in Polish (docs/06-polish-language-plan.md, L6); the expected texts come from
    // the translation files (e2e/texts.ts). The language tests choose their own browser language.
    { name: 'desktop-pl', use: { ...devices['Desktop Chrome'], locale: 'pl-PL' }, testIgnore: /languages\.spec/ },
  ],
  webServer: {
    command: 'npm run start:dev-user',
    url: 'https://localhost:7100',
    ignoreHTTPSErrors: true,
    reuseExistingServer: true,
    timeout: 180_000,
  },
});
