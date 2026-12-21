import en from './en.json';
import { LANGUAGES } from './language';
import pl from './pl.json';

const FILES: Record<string, object> = { en, pl };
const FORMS = new Set(['zero', 'one', 'two', 'few', 'many', 'other']);

/** Every text's key; a group of plural forms counts as one key. */
function keys(node: object, prefix = ''): string[] {
  return Object.entries(node).flatMap(([name, value]) => {
    const key = prefix + name;
    if (typeof value === 'string') {
      return [key];
    }
    return Object.keys(value as object).every((k) => FORMS.has(k)) ? [key] : keys(value as object, key + '.');
  });
}

/** The groups of plural forms, with the forms each has. */
function pluralGroups(node: object, prefix = ''): [string, string[]][] {
  return Object.entries(node).flatMap(([name, value]): [string, string[]][] => {
    if (typeof value === 'string') {
      return [];
    }
    const forms = Object.keys(value as object);
    return forms.every((k) => FORMS.has(k)) ? [[prefix + name, forms]] : pluralGroups(value as object, prefix + name + '.');
  });
}

describe('translation files', () => {
  it('exist for every language', () => {
    expect(Object.keys(FILES).sort()).toEqual([...LANGUAGES].sort());
  });

  it('have the same keys in every language', () => {
    const english = keys(en).sort();
    for (const [language, file] of Object.entries(FILES)) {
      expect(keys(file).sort(), language).toEqual(english);
    }
  });

  it('have every plural form the language needs', () => {
    for (const [language, file] of Object.entries(FILES)) {
      const needed = new Intl.PluralRules(language).resolvedOptions().pluralCategories;
      for (const [key, forms] of pluralGroups(file)) {
        expect(forms.slice().sort(), `${language} ${key}`).toEqual([...needed].sort());
      }
    }
  });

  it('have no empty texts', () => {
    const texts = (node: object): string[] =>
      Object.values(node).flatMap((v) => (typeof v === 'string' ? [v] : texts(v as object)));
    for (const [language, file] of Object.entries(FILES)) {
      expect(texts(file).filter((t) => t.trim() === ''), language).toEqual([]);
    }
  });
});
