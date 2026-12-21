import { CountryList } from './country-list';

describe('CountryList', () => {
  it('has the same countries as the API', () => {
    const all = CountryList.all('en');
    expect(all.length).toBeGreaterThanOrEqual(249);
    expect(new Set(all.map((c) => c.code)).size).toBe(all.length);
  });

  it('looks names up by exact code', () => {
    expect(CountryList.name('PL', 'en')).toBe('Poland');
    expect(CountryList.name('pl', 'en')).toBeNull();
    expect(CountryList.name(null, 'en')).toBeNull();
    expect(CountryList.name('AX', 'en')).toBe('Åland Islands');
  });

  it('has Polish names, in Polish order', () => {
    expect(CountryList.name('DE', 'pl')).toBe('Niemcy');
    expect(CountryList.name('XK', 'pl')).toBe('Kosowo');
    const codes = CountryList.all('pl').map((c) => c.code);
    expect(codes.length).toBe(CountryList.all('en').length);
    // "Łotwa" comes after "Luksemburg" and before "Macedonia", as Polish sorts Ł after L.
    expect(codes.indexOf('LV')).toBeGreaterThan(codes.indexOf('LU'));
    expect(codes.indexOf('LV')).toBeLessThan(codes.indexOf('MK'));
    // "Chiny" before "Czechy".
    expect(codes.indexOf('CN')).toBeLessThan(codes.indexOf('CZ'));
  });
});
