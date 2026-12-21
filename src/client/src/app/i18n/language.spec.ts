import { chooseLanguage } from './language';

describe('chooseLanguage', () => {
  it('uses the saved choice first', () => {
    expect(chooseLanguage('en', ['pl-PL', 'pl'])).toBe('en');
    expect(chooseLanguage('pl', ['en-US'])).toBe('pl');
  });

  it("otherwise takes the first of the browser's languages that the app has", () => {
    expect(chooseLanguage(null, ['pl-PL', 'en-US'])).toBe('pl');
    expect(chooseLanguage(null, ['de-DE', 'PL', 'en'])).toBe('pl');
    expect(chooseLanguage(null, ['de-DE', 'en-GB', 'pl'])).toBe('en');
  });

  it('ignores a saved value that is not a language of the app', () => {
    expect(chooseLanguage('de', ['pl'])).toBe('pl');
  });

  it('falls back to English', () => {
    expect(chooseLanguage(null, ['de-DE', 'fr'])).toBe('en');
    expect(chooseLanguage(null, [])).toBe('en');
  });
});
