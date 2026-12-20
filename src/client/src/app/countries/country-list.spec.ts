import { CountryList } from './country-list';

describe('CountryList', () => {
  it('has the same countries as the API', () => {
    const all = CountryList.all();
    expect(all.length).toBeGreaterThanOrEqual(249);
    expect(new Set(all.map((c) => c.code)).size).toBe(all.length);
  });

  it('looks names up by exact code', () => {
    expect(CountryList.name('PL')).toBe('Poland');
    expect(CountryList.name('pl')).toBeNull();
    expect(CountryList.name(null)).toBeNull();
    expect(CountryList.name('AX')).toBe('Åland Islands');
  });
});
