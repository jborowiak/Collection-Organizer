import { TestBed } from '@angular/core/testing';
import { I18n, provideI18n } from './i18n';
import { LANGUAGE_KEY } from './language';
import { literal, say } from './message';

describe('I18n', () => {
  let i18n: I18n;

  beforeEach(async () => {
    localStorage.removeItem(LANGUAGE_KEY);
    TestBed.configureTestingModule({ providers: [provideI18n()] });
    i18n = TestBed.inject(I18n);
    await i18n.use('en');
  });

  afterEach(() => localStorage.removeItem(LANGUAGE_KEY));

  it('translates keys with values', () => {
    expect(i18n.t('nav.add')).toBe('Add item');
    expect(i18n.t('add.open', { name: 'Café' })).toBe('Open "Café"');
    expect(i18n.t(say('errors.status', { status: 500 }))).toBe('The server answered with an error (500). Please try again.');
  });

  it('chooses the plural form and writes the count in the language', () => {
    expect(i18n.t('collection.total', { count: 1 })).toBe('1 item');
    expect(i18n.t('collection.total', { count: 10000 })).toBe('10,000 items');
  });

  it('uses a plain key with a count as it is', () => {
    expect(i18n.t('people.noBags', { count: 0 })).toBe('No bags');
  });

  it("shows a message's own text when its key is unknown", () => {
    expect(i18n.t(literal('Another person has this name.'))).toBe('Another person has this name.');
    expect(i18n.t({ key: 'errors.unknownCode', text: 'Fallback.' })).toBe('Fallback.');
    expect(i18n.t({ key: 'errors.gone', text: 'Fallback.' })).toBe('This no longer exists. Please reload the page.');
  });

  it('switches the language, remembers it and sets <html lang>', async () => {
    await i18n.use('pl');
    expect(i18n.language()).toBe('pl');
    expect(localStorage.getItem(LANGUAGE_KEY)).toBe('pl');
    expect(document.documentElement.lang).toBe('pl');
  });
});
