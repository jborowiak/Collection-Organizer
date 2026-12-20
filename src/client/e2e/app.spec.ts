import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, choosePhoto, createItem, deleteItemsNamed, deletePeopleNamed, drawBagPhoto, uniqueName } from './helpers';

let api: APIRequestContext;
/** Names of the items a test made; deleted after it, whether it passed or not. */
let made: string[] = [];

test.beforeAll(async () => {
  api = await apiContext();
});

test.afterAll(async () => {
  await api.dispose();
});

test.beforeEach(async ({ page }) => {
  made = [];
  // Signed in before: "/" starts the app instead of the landing page (js/boot.js).
  await page.addInitScript(() => localStorage.setItem('sugarbags.signedIn', '1'));
});

test.afterEach(async () => {
  for (const name of made) {
    await deleteItemsNamed(api, name);
  }
});

test('a guest sees the landing page', async ({ browser }) => {
  const guest = await browser.newPage();
  await guest.goto('/');
  await expect(guest.getByRole('heading', { level: 1, name: /Know in seconds/ })).toBeVisible();
  await expect(guest.locator('#app')).toBeHidden();
  await guest.close();
});

test('home shows the stats', async ({ page }, info) => {
  const name = uniqueName(info, 'stats');
  made.push(name);
  await createItem(api, { name });

  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: 'Your collection' })).toBeVisible();
  const summary = page.getByRole('region', { name: 'Collection summary' });
  await expect(summary).toContainText(/sugar bags?/);
  await expect(summary).toContainText('with a photo');
  await page.getByRole('link', { name: 'Browse collection' }).click();
  await expect(page).toHaveURL(/\/collection$/);
});

test('browse, filter and open an item', async ({ page }, info) => {
  const name = uniqueName(info, 'browse');
  made.push(name);
  await createItem(api, { name, city: 'Lisboa', countryCode: 'PT' });

  await page.goto('/collection');
  await expect(page.getByRole('heading', { level: 1, name: 'Collection' })).toBeVisible();
  await page.getByRole('searchbox', { name: 'Filter by name' }).fill(name);
  const tile = page.locator('.tile', { hasText: name });
  await expect(tile).toHaveCount(1);
  await expect(page.locator('.tile')).toHaveCount(1);

  await tile.click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await expect(page.locator('.details')).toContainText('Portugal');
  await expect(page.locator('.details')).toContainText('Lisboa');
  await expect(page).toHaveTitle(`${name} · Sugar Bags`);

  // Back to the same filtered list.
  await page.getByRole('link', { name: 'Collection' }).first().click();
  await expect(page.getByRole('searchbox', { name: 'Filter by name' })).toHaveValue(name);
});

test('edit and delete an item', async ({ page }, info) => {
  const name = uniqueName(info, 'edit');
  made.push(name, name + ' changed');
  const id = await createItem(api, { name });

  await page.goto(`/items/${id}`);
  await page.getByRole('button', { name: 'Edit', exact: true }).click();
  await page.getByLabel('Year acquired').fill('1700');
  await page.getByLabel('Year acquired').blur();
  await expect(page.getByText('A year from 1800.')).toBeVisible();
  await page.getByLabel('Year acquired').fill('2020');
  await page.getByLabel('Name').fill(name + ' changed');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: name + ' changed' })).toBeVisible();
  await expect(page.locator('.details')).toContainText('2020');

  await page.getByRole('button', { name: 'Delete item' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page).toHaveURL(/\/collection$/);
  expect((await api.get(`/api/items/${id}`)).status()).toBe(404);
});

test('add an item with a photo: check, decide "new", save', async ({ page }, info) => {
  const name = uniqueName(info, 'photo');
  made.push(name);

  await page.goto('/add');
  await expect(page.getByRole('heading', { level: 1, name: 'Add item' })).toBeVisible();
  await choosePhoto(page, await drawBagPhoto(page, Date.now() % 1000));

  await expect(page.getByAltText('Your bag, cut out')).toBeVisible();
  await page.getByLabel('Name (optional)').fill(name);
  await page.getByRole('button', { name: 'Check if I already have it' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Do I already have it?' })).toBeVisible();
  await expect(page.getByRole('button', { name: /add to collection/i })).toBeEnabled({ timeout: 60_000 });

  // A candidate, if there is one, can be compared first.
  const candidates = page.locator('.candidate');
  if ((await candidates.count()) > 0) {
    await candidates.first().click();
    await expect(page.getByRole('heading', { level: 1, name: 'Compare' })).toBeVisible();
    await expect(page.getByText('Your new bag')).toBeVisible();
    await page.getByRole('button', { name: 'All results' }).click();
  }

  await page.getByRole('button', { name: /add to collection/i }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'New item' })).toBeVisible();
  await expect(page.getByLabel('Name (optional)')).toHaveValue(name);
  await page.getByRole('button', { name: 'Save to collection' }).click();

  await expect(page).toHaveURL(/\/items\/[0-9a-f-]{36}$/, { timeout: 60_000 });
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await expect(page.locator('.photo')).toHaveCount(1);
});

test('a check by name only', async ({ page }, info) => {
  const name = uniqueName(info, 'name only');
  made.push(name);
  await createItem(api, { name });

  await page.goto('/add');
  await page.getByRole('button', { name: 'Skip photo' }).click();
  await expect(page.getByText('No photo', { exact: true })).toBeVisible();
  await page.getByLabel('Name').fill(name);
  await page.getByRole('button', { name: 'Check if I already have it' }).click();

  const candidate = page.locator('.candidate', { hasText: name });
  await expect(candidate).toBeVisible({ timeout: 60_000 });
  await expect(candidate).toContainText('Matched by name only — no photo');
  await page.getByRole('button', { name: "It's a duplicate — don't add" }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Already in your collection' })).toBeVisible();
});

test('rename a person', async ({ page }, info) => {
  const name = uniqueName(info, 'person');
  const person = uniqueName(info, 'From');
  made.push(name);
  await createItem(api, { name, from: person });

  try {
    await page.goto('/people');
    await page.getByRole('button', { name: `Edit ${person}` }).click();
    await page.getByLabel('Name').fill(person + ' renamed');
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(page.locator('.people')).toContainText(person + ' renamed');
    await expect(page.getByRole('button', { name: `Remove ${person} renamed` })).toBeDisabled();
  } finally {
    await deleteItemsNamed(api, name);
    await deletePeopleNamed(api, person);
  }
});
