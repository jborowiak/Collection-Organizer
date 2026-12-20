import countries from './countries.json';

/** A country as stored (the ISO 3166-1 alpha-2 code) and shown. */
export interface Country {
  code: string;
  name: string;
}

// countries.json is written from SugarBags.Countries.CountryList by a .NET test
// (ClientCountriesTests), so the choices are exactly those the API accepts. It is in the order
// shown: by English name, accents ignored.
const all: readonly Country[] = countries;
const byCode = new Map(all.map((c) => [c.code, c.name]));

export const CountryList = {
  /** All countries, in the order they are shown. */
  all(): readonly Country[] {
    return all;
  },

  /** The name to show; null for no code or one that is not in the list. */
  name(code: string | null | undefined): string | null {
    return code == null ? null : (byCode.get(code) ?? null);
  },
};
