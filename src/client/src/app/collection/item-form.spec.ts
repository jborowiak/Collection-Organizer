import { ApiError } from '../api/api-error';
import { ItemDetails } from '../api/models';
import { say } from '../i18n/message';
import { ItemForm } from './item-form';

const item: ItemDetails = {
  id: '1',
  name: 'Café Central',
  description: null,
  countryCode: 'AT',
  city: 'Wien',
  yearAcquired: 2020,
  tags: null,
  from: null,
  createdAt: '2026-01-01T00:00:00Z',
  photos: [],
};

describe('ItemForm', () => {
  it('starts valid and unmodified, like a fresh EditForm', () => {
    const form = ItemForm.of(item);
    expect(form.cssClass('name')).toBe('valid');
    expect(form.value('yearAcquired')).toBe('2020');
    expect(form.messages('name')).toEqual([]);
  });

  it('checks a field when it changes and marks it modified', () => {
    const form = ItemForm.of(item);
    form.set('city', 'x'.repeat(201));
    expect(form.messages('city')).toEqual([{ key: 'form.maxLength', params: { max: 200 } }]);
    expect(form.cssClass('city')).toBe('modified invalid');

    form.set('city', 'Graz');
    expect(form.cssClass('city')).toBe('modified valid');
  });

  it('checks the year like the Blazor form', () => {
    const form = ItemForm.empty();
    form.set('yearAcquired', '1799');
    expect(form.messages('yearAcquired')).toEqual([{ key: 'form.yearFrom', params: { min: 1800 } }]);
    form.set('yearAcquired', '20.5');
    expect(form.messages('yearAcquired')).toEqual([{ key: 'form.year' }]);
    form.set('yearAcquired', '');
    expect(form.messages('yearAcquired')).toEqual([]);
  });

  it('checks every field on submit', () => {
    const form = ItemForm.empty();
    expect(form.validate()).toBe(true);
    form.set('description', 'x'.repeat(4001));
    expect(form.validate()).toBe(false);
  });

  it('sends trimmed values and leaves empty ones out', () => {
    const form = ItemForm.of(item);
    form.set('name', '  New name ');
    form.set('countryCode', '');
    form.set('tags', '   ');
    expect(form.toInput()).toEqual({
      name: 'New name',
      description: null,
      countryCode: null,
      city: 'Wien',
      yearAcquired: 2020,
      tags: null,
      from: null,
    });
  });

  it("shows the API's field errors until the field changes", () => {
    const form = ItemForm.of(item);
    form.showServerErrors(new ApiError(say('errors.correctFields'), 400, { YearAcquired: ['Not in the future.'] }));
    expect(form.messages('yearAcquired')).toEqual([{ text: 'Not in the future.' }]);
    expect(form.cssClass('yearAcquired')).toBe('invalid');

    form.set('yearAcquired', '2021');
    expect(form.messages('yearAcquired')).toEqual([]);
  });
});
