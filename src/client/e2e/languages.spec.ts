import { Browser, BrowserContext } from '@playwright/test';
import { expect, landingKeys, landingTexts, test, Text } from './texts';

/**
 * Choosing the language (FR-60, docs/06-polish-language-plan.md L6): the saved choice, else the
 * browser's languages, else English. Each test sets the browser language itself.
 */
const english = new Text('en');
const polish = new Text('pl');

async function browserIn(browser: Browser, locale: string, saved?: string, signedIn = false): Promise<BrowserContext> {
  const context = await browser.newContext({ locale, ignoreHTTPSErrors: true });
  await context.addInitScript(
    ([saved, signedIn]) => {
      // Only before the first page: later loads keep what the test did.
      if (sessionStorage.getItem('e2e.started')) {
        return;
      }
      sessionStorage.setItem('e2e.started', '1');
      if (saved) {
        localStorage.setItem('language', saved);
      }
      if (signedIn) {
        localStorage.setItem('sugarbags.signedIn', '1');
      }
    },
    [saved ?? '', signedIn] as const,
  );
  return context;
}

test('the landing page follows the browser language on a first visit', async ({ browser }) => {
  for (const [locale, language] of [['pl-PL', 'pl'], ['en-GB', 'en'], ['de-DE', 'en']] as const) {
    const context = await browserIn(browser, locale);
    const page = await context.newPage();
    await page.goto('/');
    await expect(page.getByRole('heading', { level: 1, name: landingTexts(language)['heroTitle'] })).toBeVisible();
    await expect(page.locator('html')).toHaveAttribute('lang', language);
    await expect(page).toHaveTitle(landingTexts(language)['title']);
    await context.close();
  }
});

test('the app follows the browser language on a first visit', async ({ browser }) => {
  for (const [locale, text] of [['pl-PL', polish], ['en-US', english]] as const) {
    const context = await browserIn(browser, locale, undefined, true);
    const page = await context.newPage();
    await page.goto('/');
    await expect(page.getByRole('heading', { level: 1, name: text.of('home.title') })).toBeVisible();
    await expect(page).toHaveTitle(text.of('titles.home'));
    await context.close();
  }
});

test('the landing switcher changes the language and it is remembered', async ({ browser }) => {
  const context = await browserIn(browser, 'pl-PL');
  const page = await context.newPage();
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: landingTexts('pl')['heroTitle'] })).toBeVisible();

  await page.getByRole('button', { name: 'English' }).click();
  await expect(page.getByRole('heading', { level: 1, name: landingTexts('en')['heroTitle'] })).toBeVisible();
  await expect(page.getByRole('button', { name: 'English' })).toHaveAttribute('aria-pressed', 'true');

  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: landingTexts('en')['heroTitle'] })).toBeVisible();
  await context.close();
});

test('the app switcher changes the language at once and it is remembered', async ({ browser }) => {
  const context = await browserIn(browser, 'en-US', undefined, true);
  const page = await context.newPage();
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: english.of('home.title') })).toBeVisible();

  await page.getByRole('button', { name: 'Polski' }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: polish.of('home.title') })).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'pl');
  await expect(page).toHaveTitle(polish.of('titles.home'));

  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: polish.of('home.title') })).toBeVisible();
  await context.close();
});

test('a saved choice wins over the browser language', async ({ browser }) => {
  const context = await browserIn(browser, 'pl-PL', 'en', true);
  const page = await context.newPage();
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: english.of('home.title') })).toBeVisible();
  await context.close();

  const guest = await browserIn(browser, 'pl-PL', 'en');
  const landing = await guest.newPage();
  await landing.goto('/');
  await expect(landing.getByRole('heading', { level: 1, name: landingTexts('en')['heroTitle'] })).toBeVisible();
  await guest.close();
});

test('every landing page text has a Polish translation', () => {
  const polishTexts = landingTexts('pl');
  const keys = landingKeys();
  expect(keys.length).toBeGreaterThan(20);
  expect(keys.filter((key) => !(key in polishTexts))).toEqual([]);
  expect(Object.keys(polishTexts).filter((key) => !keys.includes(key))).toEqual([]);
});
