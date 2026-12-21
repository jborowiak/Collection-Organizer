import { APIRequestContext, expect, Page, request, TestInfo } from '@playwright/test';
import { Text } from './texts';

/** The local API in development-user mode: no token needed. */
export const API = 'https://localhost:7200';

/** A name no other test (or project) uses, so tests can find exactly their own items. */
export function uniqueName(info: TestInfo, what: string): string {
  return `E2E ${what} ${info.project.name} ${Date.now().toString(36)}`;
}

export async function apiContext(): Promise<APIRequestContext> {
  return request.newContext({ baseURL: API, ignoreHTTPSErrors: true });
}

/** Creates an item through the API; returns its id. */
export async function createItem(api: APIRequestContext, fields: Record<string, string>): Promise<string> {
  const response = await api.post('/api/items', { multipart: fields });
  expect(response.status(), await response.text()).toBe(201);
  return (await response.json()).id;
}

/** Deletes the items with exactly this name (and so cleans up after a test, whatever it did). */
export async function deleteItemsNamed(api: APIRequestContext, name: string): Promise<void> {
  const response = await api.get(`/api/items?name=${encodeURIComponent(name)}&pageSize=60`);
  const page = await response.json();
  for (const item of page.items as { id: string; name: string }[]) {
    if (item.name === name) {
      await api.delete(`/api/items/${item.id}`);
    }
  }
}

export async function deletePeopleNamed(api: APIRequestContext, prefix: string): Promise<void> {
  const people = (await (await api.get('/api/people')).json()) as { id: string; name: string }[];
  for (const person of people.filter((p) => p.name.startsWith(prefix))) {
    await api.delete(`/api/people/${person.id}`);
  }
}

/**
 * A photo of a made-up sugar bag on a table, drawn in the browser: no real photos are needed
 * (testdata/ is not in the repository).
 */
export async function drawBagPhoto(page: Page, seed: number): Promise<Buffer> {
  const base64 = await page.evaluate((seed) => {
    const canvas = document.createElement('canvas');
    canvas.width = 1200;
    canvas.height = 900;
    const g = canvas.getContext('2d')!;
    g.fillStyle = '#7a5c3e';
    g.fillRect(0, 0, 1200, 900);
    g.save();
    g.translate(600, 450);
    g.rotate(-0.08);
    g.fillStyle = `hsl(${(seed * 47) % 360} 70% 55%)`;
    g.fillRect(-330, -220, 660, 440);
    g.fillStyle = '#fff';
    g.beginPath();
    g.arc(0, -40, 110, 0, Math.PI * 2);
    g.fill();
    g.fillStyle = '#1d2424';
    g.font = 'bold 64px sans-serif';
    g.textAlign = 'center';
    g.fillText(`CAFÉ ${seed}`, 0, 150);
    g.restore();
    return canvas.toDataURL('image/jpeg', 0.92).split(',')[1];
  }, seed);
  return Buffer.from(base64, 'base64');
}

/** Chooses the photo in the app's photo step and accepts the corners. */
export async function choosePhoto(page: Page, text: Text, photo: Buffer): Promise<void> {
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: text.of('capture.choose') }).click();
  await (await chooser).setFiles({ name: 'bag.jpg', mimeType: 'image/jpeg', buffer: photo });
  const use = page.getByRole('button', { name: text.of('capture.use') });
  await expect(use).toBeEnabled({ timeout: 60_000 });
  await use.click();
}
