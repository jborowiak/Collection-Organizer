import { APIRequestContext } from '@playwright/test';
import { apiContext, choosePhoto, createItem, deleteItemsNamed, deletePeopleNamed, drawBagPhoto, uniqueName } from './helpers';
import { expect, landingTexts, test } from './texts';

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

test('a guest sees the landing page', async ({ browser, text }) => {
  const guest = await browser.newPage();
  await guest.goto('/');
  const heading = landingTexts(text.language)['heroTitle'];
  await expect(guest.getByRole('heading', { level: 1, name: heading })).toBeVisible();
  await expect(guest.locator('#app')).toBeHidden();
  await guest.close();
});

test('home shows the stats', async ({ page, text }, info) => {
  const name = uniqueName(info, 'stats');
  made.push(name);
  await createItem(api, { name });

  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1, name: text.of('home.title') })).toBeVisible();
  const summary = page.getByRole('region', { name: text.of('home.summary') });
  await expect(summary).toContainText(text.pattern('home.bags'));
  await expect(summary).toContainText(text.pattern('home.withPhoto'));
  await page.getByRole('link', { name: text.of('home.browse') }).click();
  await expect(page).toHaveURL(/\/collection$/);
});

test('browse, filter and open an item', async ({ page, text }, info) => {
  const name = uniqueName(info, 'browse');
  made.push(name);
  await createItem(api, { name, city: 'Lisboa', countryCode: 'PT' });

  await page.goto('/collection');
  await expect(page.getByRole('heading', { level: 1, name: text.of('nav.collection') })).toBeVisible();
  await page.getByRole('searchbox', { name: text.of('collection.filter') }).fill(name);
  const tile = page.locator('.tile', { hasText: name });
  await expect(tile).toHaveCount(1);
  await expect(page.locator('.tile')).toHaveCount(1);

  await tile.click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await expect(page.locator('.details')).toContainText(text.country('PT'));
  await expect(page.locator('.details')).toContainText('Lisboa');
  await expect(page).toHaveTitle(text.of('titles.item', { name }));

  // Back to the same filtered list.
  await page.getByRole('link', { name: text.of('nav.collection') }).first().click();
  await expect(page.getByRole('searchbox', { name: text.of('collection.filter') })).toHaveValue(name);
});

test('edit and delete an item', async ({ page, text }, info) => {
  const name = uniqueName(info, 'edit');
  made.push(name, name + ' changed');
  const id = await createItem(api, { name });

  await page.goto(`/items/${id}`);
  await page.getByRole('button', { name: text.of('common.edit'), exact: true }).click();
  await page.getByLabel(text.of('fields.year')).fill('1700');
  await page.getByLabel(text.of('fields.year')).blur();
  await expect(page.getByText(text.of('form.yearFrom', { min: 1800 }))).toBeVisible();
  await page.getByLabel(text.of('fields.year')).fill('2020');
  await page.getByLabel(text.of('fields.nameOptional')).fill(name + ' changed');
  await page.getByRole('button', { name: text.of('common.save'), exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: name + ' changed' })).toBeVisible();
  await expect(page.locator('.details')).toContainText('2020');

  await page.getByRole('button', { name: text.of('item.deleteItem') }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: text.of('common.delete') }).click();
  await expect(page).toHaveURL(/\/collection$/);
  expect((await api.get(`/api/items/${id}`)).status()).toBe(404);
});

test('add an item with a photo: check, decide "new", save', async ({ page, text }, info) => {
  const name = uniqueName(info, 'photo');
  made.push(name);

  await page.goto('/add');
  await expect(page.getByRole('heading', { level: 1, name: text.of('add.titleAdd') })).toBeVisible();
  await choosePhoto(page, text, await drawBagPhoto(page, Date.now() % 1000));

  await expect(page.getByAltText(text.of('add.cutOutAlt'))).toBeVisible();
  await page.getByLabel(text.of('fields.nameOptional')).fill(name);
  await page.getByRole('button', { name: text.of('add.check') }).click();
  await expect(page.getByRole('heading', { level: 1, name: text.of('add.titleCheck') })).toBeVisible();
  await expect(page.getByRole('button', { name: text.pattern('add.markNew', 'add.addToCollection') })).toBeEnabled({ timeout: 60_000 });

  // A candidate, if there is one, can be compared first.
  const candidates = page.locator('.candidate');
  if ((await candidates.count()) > 0) {
    await candidates.first().click();
    await expect(page.getByRole('heading', { level: 1, name: text.of('add.titleCompare') })).toBeVisible();
    await expect(page.getByText(text.of('compare.yourNew'))).toBeVisible();
    await page.getByRole('button', { name: text.of('add.allResults') }).click();
  }

  await page.getByRole('button', { name: text.pattern('add.markNew', 'add.addToCollection') }).click();
  await expect(page.getByRole('heading', { level: 1, name: text.of('add.titleDetails') })).toBeVisible();
  await expect(page.getByLabel(text.of('fields.nameOptional'))).toHaveValue(name);
  await page.getByRole('button', { name: text.of('add.saveToCollection') }).click();

  await expect(page).toHaveURL(/\/items\/[0-9a-f-]{36}$/, { timeout: 60_000 });
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await expect(page.locator('.photo')).toHaveCount(1);
});

test('a check by name only', async ({ page, text }, info) => {
  const name = uniqueName(info, 'name only');
  made.push(name);
  await createItem(api, { name });

  await page.goto('/add');
  await page.getByRole('button', { name: text.of('capture.skip') }).click();
  await expect(page.getByText(text.of('add.noPhoto'), { exact: true })).toBeVisible();
  await page.getByLabel(text.of('fields.name'), { exact: true }).fill(name);
  await page.getByRole('button', { name: text.of('add.check') }).click();

  const candidate = page.locator('.candidate', { hasText: name });
  await expect(candidate).toBeVisible({ timeout: 60_000 });
  await expect(candidate).toContainText(text.of('match.nameOnly'));
  await page.getByRole('button', { name: text.of('add.markDuplicate') }).click();
  await expect(page.getByRole('heading', { level: 1, name: text.of('add.titleDuplicate') })).toBeVisible();
});

test('rename a person', async ({ page, text }, info) => {
  const name = uniqueName(info, 'person');
  const person = uniqueName(info, 'From');
  made.push(name);
  await createItem(api, { name, from: person });

  try {
    await page.goto('/people');
    await page.getByRole('button', { name: text.of('people.editPerson', { name: person }) }).click();
    await page.getByLabel(text.of('fields.name'), { exact: true }).fill(person + ' renamed');
    await page.getByRole('button', { name: text.of('common.save'), exact: true }).click();
    await expect(page.locator('.people')).toContainText(person + ' renamed');
    await expect(page.getByRole('button', { name: text.of('people.removePerson', { name: person + ' renamed' }) })).toBeDisabled();
  } finally {
    await deleteItemsNamed(api, name);
    await deletePeopleNamed(api, person);
  }
});
