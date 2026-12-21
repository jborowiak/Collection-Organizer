import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_ADDRESS, ApiClient, apiAddress, formatShare } from './api-client';
import { ApiError } from './api-error';

describe('ApiClient', () => {
  let api: ApiClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_ADDRESS, useValue: 'https://api.test/' },
      ],
    });
    api = TestBed.inject(ApiClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function failWith(status: number, body: object | string | null): Promise<ApiError> {
    const answer = api.getStats();
    http.expectOne('https://api.test/api/stats').flush(body, { status, statusText: 'Error' });
    try {
      await answer;
    } catch (e) {
      expect(e).toBeInstanceOf(ApiError);
      return e as ApiError;
    }
    throw new Error('No error');
  }

  it('reads the stats', async () => {
    const answer = api.getStats();
    http.expectOne('https://api.test/api/stats').flush({ itemCount: 3, itemsWithPhotos: 1, shareWithPhotos: 0.33 });
    expect((await answer).itemCount).toBe(3);
  });

  it('builds the item query like the Blazor client', async () => {
    const answer = api.listItems({
      name: '  Café Central ',
      withoutPhotoOnly: true,
      sort: 'Name',
      page: 2,
      country: 'none',
    });
    http
      .expectOne('https://api.test/api/items?sort=name&page=2&pageSize=60&name=Caf%C3%A9%20Central&country=none&hasPhoto=false')
      .flush({ items: [], total: 0, page: 2, pageSize: 60 });
    expect((await answer).total).toBe(0);
  });

  it('returns null for an item that no longer exists', async () => {
    const answer = api.getItem('42');
    http.expectOne('https://api.test/api/items/42').flush(null, { status: 404, statusText: 'Not Found' });
    expect(await answer).toBeNull();
  });

  it('explains a server that cannot be reached', async () => {
    const answer = api.getStats();
    http.expectOne('https://api.test/api/stats').error(new ProgressEvent('error'));
    await expect(answer).rejects.toMatchObject({ detail: { key: 'errors.unreachable' } });
  });

  it('explains a refused sign-in', async () => {
    expect((await failWith(401, null)).detail).toEqual({ key: 'errors.signInRejected' });
  });

  it('shows the account ID of an account that is not allowed', async () => {
    const error = await failWith(403, { accountId: 'abc-123' });
    expect(error.detail).toEqual({ key: 'errors.accountNotAllowed', params: { id: 'abc-123' } });
  });

  it('asks to correct the marked fields and keeps the field errors', async () => {
    const error = await failWith(400, { title: 'Invalid', errors: { name: ['Too long.'] } });
    expect(error.detail).toEqual({ key: 'errors.correctFields' });
    expect(error.errors['name']).toEqual(['Too long.']);
    expect(error.status).toBe(400);
  });

  it("shows the problem's detail", async () => {
    expect((await failWith(409, { detail: 'Another person has this name.' })).detail).toEqual({ text: 'Another person has this name.' });
  });

  it("translates the problem's detail by its code", async () => {
    const error = await failWith(409, { detail: 'Another person already has this name.', code: 'personNameTaken', values: null });
    expect(error.detail).toEqual({ key: 'errors.personNameTaken', text: 'Another person already has this name.' });
  });

  it('translates field errors by their codes, keeping the text for unknown ones', async () => {
    const error = await failWith(400, {
      errors: { name: ['At most 200 characters.'], city: ['Old API text.'] },
      codes: { name: [{ code: 'tooLong', values: { max: 200 } }] },
    });
    expect(error.fieldErrors()).toEqual({
      name: [{ key: 'errors.tooLong', params: { max: 200 }, text: 'At most 200 characters.' }],
      city: [{ text: 'Old API text.' }],
    });
  });

  it('falls back to the status code', async () => {
    expect((await failWith(500, 'oops')).detail).toEqual({ key: 'errors.status', params: { status: 500 } });
  });

  it('sends the item fields, the check and the photo with corners as form fields', async () => {
    const answer = api.createItem(
      { name: 'Bag', description: ' ', countryCode: 'PL', city: null, yearAcquired: 2024, tags: null, from: 'Ann' },
      { content: new Blob(['x'], { type: 'image/png' }), contentType: 'image/png', corners: [0, 0.1, 1, 0.123456, 1, 1, 0, 1] },
      null,
    );
    const request = http.expectOne('https://api.test/api/items');
    const form = request.request.body as FormData;
    expect(form.get('name')).toBe('Bag');
    expect(form.has('description')).toBe(false);
    expect(form.get('countryCode')).toBe('PL');
    expect(form.get('yearAcquired')).toBe('2024');
    expect(form.get('from')).toBe('Ann');
    expect(form.has('checkId')).toBe(false);
    expect((form.get('photo') as File).name).toBe('photo.png');
    expect(form.get('corners')).toBe('0,0.1,1,0.12346,1,1,0,1');
    request.flush({ id: '1', name: 'Bag', photos: [] });
    await answer;
  });

  it('sends the decision as JSON', async () => {
    const answer = api.decide('c1', 'Duplicate', 'i1');
    const request = http.expectOne('https://api.test/api/duplicate-checks/c1/decision');
    expect(request.request.body).toEqual({ decision: 'Duplicate', itemId: 'i1' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await answer;
  });
});

describe('formatShare', () => {
  it('writes at most five decimals without trailing zeros', () => {
    expect(formatShare(0.5)).toBe('0.5');
    expect(formatShare(0.123456)).toBe('0.12346');
    expect(formatShare(1)).toBe('1');
    expect(formatShare(0.0000001)).toBe('0');
  });
});

describe('apiAddress', () => {
  it('uses the setting, or the page origin when it is empty', () => {
    expect(apiAddress('https://api.test', 'https://web.test')).toBe('https://api.test/');
    expect(apiAddress('https://api.test/', 'https://web.test')).toBe('https://api.test/');
    expect(apiAddress('', 'https://web.test')).toBe('https://web.test/');
  });
});
