import countries from './countries.json';

/** A country as stored (the ISO 3166-1 alpha-2 code) and shown. */
export interface Country {
  code: string;
  name: string;
}

// countries.json is written from SugarBags.Countries.CountryList by a .NET test
// (ClientCountriesTests), so the choices are exactly those the API accepts. It is in the order
// shown in English: by English name, accents ignored. Other languages take the names the browser
// knows (Intl.DisplayNames) and sort them by their own rules; the English name stands in for any
// the browser does not know.
const english: readonly Country[] = countries;
const lists = new Map<string, { all: readonly Country[]; byCode: Map<string, string> }>();

function list(language: string): { all: readonly Country[]; byCode: Map<string, string> } {
  let found = lists.get(language);
  if (!found) {
    let all = english;
    if (language !== 'en') {
      const names = new Intl.DisplayNames([language], { type: 'region', fallback: 'none' });
      const collator = new Intl.Collator(language, { sensitivity: 'base' });
      all = english
        .map((c) => ({ code: c.code, name: names.of(c.code) ?? c.name }))
        .sort((a, b) => collator.compare(a.name, b.name));
    }
    found = { all, byCode: new Map(all.map((c) => [c.code, c.name])) };
    lists.set(language, found);
  }
  return found;
}

export const CountryList = {
  /** All countries, in the order they are shown in the language. */
  all(language: string): readonly Country[] {
    return list(language).all;
  },

  /** The name to show; null for no code or one that is not in the list. */
  name(code: string | null | undefined, language: string): string | null {
    return code == null ? null : (list(language).byCode.get(code) ?? null);
  },
};
