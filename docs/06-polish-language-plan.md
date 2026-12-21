# Sugar Bag Collection Organizer — Polish Language Plan

| | |
|---|---|
| **Document** | Plan for adding a Polish version of the web app |
| **Version** | 0.3 (L5: the Polish landing texts in `js/landing-pl.js`, loaded only for Polish guests; the manifest stays as it is; 0.2, L2: translation files bundled in `src/app/i18n/` instead of `public/i18n/`; plurals with `Intl.PluralRules` instead of `transloco-messageformat`; switcher in the app bar; 0.1: first draft) |
| **Related** | `02-architecture.md` (§4.1, §9), `05-angular-migration-plan.md`, `ideas.md` |

---

## Goal

The web app at `https://sucrology.app` is available in **English and Polish**. It opens in the user's language on the first visit. The user can switch the language at any time, without reloading the page, and the choice is remembered. There is still one build, one deployment and one service worker.

## Decisions

| Decision | Reason |
|---|---|
| **Runtime translation with Transloco** (`@jsverse/transloco`, MIT), not Angular's built-in compile-time i18n (`@angular/localize`) | Built-in i18n makes one build per language (`/en/`, `/pl/`). That means two deployments on Static Web Apps, a service worker per language, routing rules, screen tests per build, and a page reload to switch. Transloco keeps one build and switches instantly. It works with signals and zoneless change detection |
| **Translations in JSON files**: `src/app/i18n/en.json` and `pl.json`, with keys grouped by screen (`collection.filter`, `add.check`, …), each built into its own chunk and loaded on demand. *Changed in L2 (v0.2): not `public/i18n/`* | Easy to review and diff; only the active language is downloaded. As build chunks they get hashed names (no stale copies after a release) and the service worker keeps them with the app's other scripts |
| **Plurals as groups of forms** (`"total": { "one": …, "few": …, "many": …, "other": … }`), the form chosen with the browser's `Intl.PluralRules`. *Changed in L2 (v0.2): not ICU MessageFormat with `@jsverse/transloco-messageformat`, which builds functions with `new Function` at run time and would block a strict Content Security Policy (`ideas.md`)* | Polish has several plural forms (1 *torebka*, 2–4 *torebki*, 5+ *torebek*). A plain `count === 1 ? … : …` can't express them |
| **Default language**: saved choice → `navigator.languages` → English (see "Choosing the language") | Respects the browser setting without guessing. IP-based location is wrong for travellers and for Poles abroad |
| **Saved choice in `localStorage`** (key `language`) | Works for guests and signed-in users alike. Storing it on the user's profile is an option for later (`ideas.md`) |
| **Language switcher in the app bar** (`EN` / `PL`), also before signing in. *Changed in L2 (v0.2): the bottom navigation on a phone has no room for it* | The only visible change to existing screens |
| **Numbers, dates and percentages in the active language**: `format.ts` passes the active language to `Intl` instead of `undefined` | Today they follow the browser's language. After this change they follow the chosen language, so a Polish screen never shows English dates |
| **Country names from `Intl.DisplayNames`** for the active language, sorted with `Intl.Collator`. `countries.json` keeps the codes and English names (the English names are still the fallback) | No second country list to maintain. Every current browser includes the Polish names |
| **API error messages by code**: the API adds a stable `code` to its ProblemDetails and field errors (e.g. `person.nameTaken`). The client translates the code and shows the API's English text when it doesn't know the code | The API stays language-neutral and the contract only grows. An older client still works |
| **User data is not translated** (item names, notes, people's names) | It's content written by the user, not interface text |
| **Landing page** (plain HTML in `index.html`): texts carry `data-i18n` attributes, and `js/boot.js` replaces them from a small built-in Polish dictionary when the language is Polish. `<html lang>` is set the same way | Guests still download no Angular, and the landing page keeps working without the app |
| **Translations drafted by Claude Code, reviewed by you** before the release | Machine-drafted interface text needs a native speaker's check |

**Licences (NFR-12):** `@jsverse/transloco` 8.4.1 (peer `@angular/core` ≥ 16) and its dependencies are MIT, except `argparse` (Python-2.0, permissive), which only its build-time configuration reader uses.

**Cost:** none.

---

## Choosing the language

```
1. localStorage "language" is "en" or "pl"          → use it
2. first entry of navigator.languages that starts
   with "pl" or "en" (e.g. "pl-PL" → "pl")           → use it
3. otherwise                                         → "en"
```

`navigator.languages` is the browser's list of preferred languages, most preferred first (for example `["pl-PL", "pl", "en-US", "en"]`). The user sets it in the browser or operating system settings. The same code runs in `boot.js` (landing page) and in the app's `LanguageService`, so both always agree. When the language changes, the service sets `<html lang>`, saves the choice and tells Transloco.

---

## Status

| # | Step | Who | Size | Done |
|---|---|---|---|---|
| L1 | Record the decision in the documents | Claude Code | S | ☑ |
| L2 | Transloco, language service and English texts | Claude Code | L | ☑ |
| L3 | Polish translation, formats and country names | Claude Code | M | ☑ |
| L4 | API error codes | Claude Code | M | ☑ |
| L5 | Landing page, page titles and PWA manifest | Claude Code | S | ☑ |
| L6 | Screen tests in both languages | Claude Code | M | ☑ |
| L7 | Review the Polish texts, release and acceptance test | You | S | ☐ |

Do the steps in this order. After L2 the app looks exactly the same as before, except for the switcher. Polish becomes visible in L3.

Ask for a step with: *"Read `CLAUDE.md` and `docs/06-polish-language-plan.md`, then implement step L2."* Each Claude Code step ends with the checks under **Done when**, a tick in the table above, and one local commit named `Step Ln: <title>`.

---

## L1 — Record the decision in the documents (Claude Code)

**Docs:** architecture §4.1, §9; requirements; `CLAUDE.md`; `ideas.md`

1. Requirements: a new functional requirement "The interface is available in English and Polish; the default language follows the browser".
2. Architecture: new **ADR-14** "Runtime translation with Transloco". Add a short "Languages" part to §4.1 (language detection, translation files, API error codes). Add a change-log entry.
3. `CLAUDE.md`: list this plan among the documents. Add a client convention: no interface text written directly in templates or code; every text has a key in `en.json` and `pl.json`.
4. `ideas.md`: tick or add the Polish language idea. Add "Save the language on the user's profile" as an open idea.

**Done when:** the documents describe the target state consistently and the change is committed.

## L2 — Transloco, language service and English texts (Claude Code)

**Docs:** this plan ("Decisions", "Choosing the language"); architecture §4.1

1. Add `@jsverse/transloco` (licence check, version in the change log). Set it up in `app.config.ts` with available languages `en`, `pl` and fallback `en`. The loader imports `src/app/i18n/{lang}.json`.
2. `i18n/language.service.ts`: detects the language as described above, exposes `language` as a signal, and has `use(lang)`, which saves the choice, sets `<html lang>` and switches Transloco. Write unit tests for the detection order.
3. Move every interface text from the templates and TypeScript (pages, layout, shared, camera, collection, `api-client.ts` messages, confirm dialogs, `aria-label`, `title`, `placeholder`, `alt`) into `en.json`, and use the `t` pipe. Texts with numbers use plural groups. Messages kept in signals (errors, validation) are `Message`s (a key with values, or the API's own text), translated when shown.
4. `pl.json` starts as a copy of `en.json`, so every key exists. It's translated in L3.
5. Add the switcher (`EN` / `PL`) to the app bar.
6. Service worker: nothing to do, the translation chunks are `*.js` files that it already keeps (changed in v0.2).
7. Unit test: `en.json` and `pl.json` have exactly the same keys.

**Done when:** `npm test`, `npm run lint`, `npm run build` and `npm run e2e` pass. In English every screen looks as before (screenshots compared). A search for quoted English text in `src/app/**/*.html` finds nothing left to translate. The switcher changes `<html lang>` and is remembered after a reload.

## L3 — Polish translation, formats and country names (Claude Code)

**Docs:** this plan

1. Translate `pl.json`. Use the plural forms (`one`, `few`, `many`, `other`) wherever a number is shown.
2. `format.ts`: `formatNumber`, `formatPercent` and `formatDate` take the active language. Callers re-render when the language signal changes.
3. `country-list.ts`: names from `new Intl.DisplayNames([lang], { type: 'region' })`, sorted with `Intl.Collator(lang)`. The English name from `countries.json` is the fallback. Write unit tests for `pl` (e.g. `DE` → *Niemcy*, sorted with Polish letters such as *Ł* in the right place).
4. Check the layouts in Polish: Polish texts are about 20–30% longer. Fix overflowing buttons, tiles and table headers without changing the English layout.

**Done when:** all checks pass. Every screen is fully Polish with the switcher on `PL`, with no English left except user data. Dates and numbers use Polish formats (`21.12.2026`, `10 000`).

## L4 — API error codes (Claude Code)

**Docs:** architecture (API section); `CatalogEndpoints.cs`, `DuplicateCheckEndpoints.cs`, `PeopleEndpoints.cs`

1. Give every user-facing message of the API (ProblemDetails `detail` and field errors, about 33 in total) a stable code, e.g. `person.nameTaken`. Add it as a `code` extension in ProblemDetails, and as a parallel `codes` dictionary next to `errors` for field errors. The English text stays.
2. Write API tests: every error response carries its code.
3. Client: `ApiError` keeps the codes. `apiMessage` and `firstFieldError` translate `errors.<code>` and fall back to the API's text. Add every code to `en.json` and `pl.json`.
4. Document the codes in the architecture (API section) and add a change-log entry.

**Done when:** `dotnet test` and the client checks pass. A duplicate person name shows the Polish message in Polish and the English message in English.

## L5 — Landing page, page titles and PWA manifest (Claude Code)

**Docs:** architecture §4.1 ("Landing page")

1. `index.html`: add `data-i18n` keys to the landing texts. `js/boot.js` picks the language the same way as the app, sets `<html lang>`, and replaces the texts from its Polish dictionary. Add a small `EN` / `PL` switcher on the landing page that writes the same `localStorage` key.
2. Translate the page titles (`document.title`, Angular route titles) through Transloco.
3. PWA manifest: keep one manifest. The app name stays as it is (a brand name). Translate `description` only if the manifest is changed anyway, and record the decision in the change log.

*As done (v0.3):* the Polish dictionary is a separate file, `js/landing-pl.js`, which `boot.js` loads only for Polish guests (English guests download nothing more); the landing page stays hidden until it has been applied, at most 3 s. The switcher (`EN` / `PL`) sits next to **Sign in** and reloads the page. Route titles are keys, translated by `TranslatedTitle` (a `TitleStrategy`) and updated when the language changes. The manifest was not changed: its name is the brand and the description is in English. The JSON-LD for search engines stays in English.

**Done when:** a guest with a Polish browser sees the Polish landing page, then the Polish app after signing in. A guest with any other browser language sees English.

## L6 — Screen tests in both languages (Claude Code)

**Docs:** `05-angular-migration-plan.md` (NG7)

1. Add a Playwright project that runs the existing tests with `locale: 'pl-PL'`. Assertions use the translation files instead of hard-coded English text.
2. Tests: a first visit follows the browser language. The switcher changes the language and is remembered. A Polish browser with a saved `en` choice shows English.

*As done:* the Polish project is `desktop-pl` (the phone layout was checked by hand; a third full run would add about two minutes). `e2e/texts.ts` gives the tests the expected texts from `en.json` / `pl.json` and the landing texts from `index.html` / `js/landing-pl.js`; `e2e/languages.spec.ts` also checks that every `data-i18n*` key in `index.html` has a Polish text and the other way round.

**Done when:** `npm run e2e` passes for both projects.

## L7 — Review the Polish texts, release and acceptance test (You)

1. Read `pl.json` and the landing page dictionary, and correct the wording.
2. Push and deploy as usual.
3. Check on your phone and desktop: the first visit in a Polish browser opens in Polish. Switch to English, reload, and English stays. Offline mode works in both languages.
4. Tick L7.
