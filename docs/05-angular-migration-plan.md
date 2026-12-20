# Sugar Bag Collection Organizer — Angular Migration Plan

| | |
|---|---|
| **Document** | Plan for replacing the Blazor web app with an Angular app |
| **Version** | 0.4 (NG6: the app as a separate chunk, no critical-CSS inlining; 0.3, NG4: own form model instead of reactive forms; 0.2, NG3: `msal-browser` with an own service instead of `msal-angular`; 0.1: first draft) |
| **Related** | `02-architecture.md` (§3.1, §4.1, §8.3, ADR-05), `03-mvp-plan.md` (steps 15–17, 21, 24), `04-domain-plan.md` |

---

## Goal

The web app at `https://sucrology.app` is an **Angular** single-page app with the **same screens, behaviour and address** as today's Blazor app. The API, database, storage, sign-in tenant and Azure resources stay as they are. Users notice at most one extra sign-in.

## Decisions

| Decision | Reason |
|---|---|
| **No visual changes.** Every screen, text, colour, size and layout stays as it is now; differences found during a step are fixed in that step | Requested by the owner: the migration changes the technology, not the app |
| **Replace the whole app, side by side.** The Angular app is built in a new folder (`src/client/`) while the Blazor app keeps running in production; the deployment switches in one step (NG8) | A single-page app cannot be split between two frameworks at the same address without iframes or micro-frontends, which would cost more than the ~3,500 lines being ported |
| **Angular 22** (stable in December 2026: 22.3.x; works with the installed Node 26): standalone components, signals, zoneless change detection, built-in control flow (`@if`, `@for`), the `@angular/build` (esbuild) builder, **Vitest** for unit tests | The defaults of a new Angular workspace; no NgModules, no zone.js |
| **A small own form model** for the item form (`collection/item-form.ts`), plain bindings for the people form. *Changed in NG4 (v0.3): not reactive forms* | It reproduces Blazor's `EditForm` exactly: a field is checked when it changes, all on submit, the API's field errors stay until the field changes, and the classes `valid`/`modified`/`invalid` give the same green and red outlines |
| **Sign-in with `@azure/msal-browser`** (MIT) and a small own service and HTTP interceptor: redirect, `localStorage` cache, `domain_hint=Google`. *Changed in NG3 (v0.2): not `@azure/msal-angular`, whose package does not say which Angular versions it supports, and whose guard and interceptor would have to be bent to the app's rules (once per tab, after sign-out, sign in again when the token expires)* | Blazor's MSAL package is a wrapper around the same `msal-browser`, so sign-in works the same way (architecture §3.1) |
| **Keep the redirect addresses** `/authentication/login-callback` and `/authentication/logout-callback` as Angular routes | No change in Entra or Google: the registered SPA redirect URIs stay valid |
| **Keep the API contract unchanged** | The API already serves a browser app from another origin (CORS for `sucrology.app` and `https://localhost:7100`) |
| **Hand-written TypeScript models** (`api/models.ts`) mirroring `ApiModels.cs`, and one `ApiClient` service with the same error messages | Same approach as now ("the client keeps its own copies of the API's data shapes"); no code generator to maintain. Generating types from `/openapi/v1.json` (openapi-typescript) is an option for later |
| **Countries:** `SugarBags.Countries` stays the single source. A test exports the list to `src/client/src/app/countries/countries.json` and fails when the checked-in file is out of date | The dropdown and display names stay identical to the API's validation without an extra request |
| **Bootstrap 5 CSS from npm** (`bootstrap`, MIT), no Bootstrap JavaScript | The current screens use Bootstrap classes (`btn`, `form-control`, …) in 14 files; keeping them makes the port a translation, not a redesign |
| **Component styles** replace `.razor.css` one to one (Angular's emulated encapsulation is the same idea as Blazor CSS isolation); `::deep` becomes a style in the parent or a global style | Keeps the look identical |
| **The small scripts become TypeScript**: `corners.js`, `photo.js`, `scroll.js`, `zoom.js`, `camera.js` turn into services and directives | No JavaScript interop layer needed any more |
| **Landing page stays plain HTML in `index.html`**; `boot.js` keeps deciding, and Angular starts only for the app (§4.1 "Landing page") | Search engines and guests get the same page as now; guests still download almost nothing |
| **Angular service worker** (`@angular/service-worker`, `ngsw-worker.js`), registered only for the app. The old address `service-worker.js` serves a **clean-up worker** that deletes Blazor's `offline-cache-*` caches and unregisters itself | Blazor's worker serves `index.html` from its cache: without the clean-up worker, installed apps would keep showing the old Blazor app |
| **Same local port**: `ng serve` on `https://localhost:7100` with the ASP.NET Core development certificate exported to PEM (git-ignored) | Redirect URIs and the API's CORS list stay valid; while both apps exist, only one runs at a time |
| **npm** as the package manager, `package-lock.json` committed; ESLint (`angular-eslint`) and Prettier | Standard tools, all MIT |
| **Screen tests with Playwright** (Apache-2.0) against the local API in development-user mode; run locally first, in CI later | Covers the idea "Automated tests for the screens" (`ideas.md`) |

**Licences (NFR-12):** Angular, MSAL, Bootstrap, Vitest, ESLint and Prettier are MIT; Playwright is Apache-2.0. All allow commercial use. Every new npm dependency still needs a licence check (step rule 2 in `CLAUDE.md`).

**Cost:** none. Static Web Apps Free serves the Angular build the same way.

### What this gives up

ADR-05 chose Blazor for **one C# UI codebase**, so that a native Android/iOS app could reuse the Razor components through .NET MAUI Blazor Hybrid. After this migration:

- The UI is TypeScript; the backend stays C# (NFR-13 is about the backend and still holds).
- A native app later would wrap the Angular app with **Capacitor** (MIT) instead of MAUI. That keeps one UI codebase, but platform code (camera, files) is then written against Capacitor plugins. `ideas.md` ("Native Android app", "iOS app") needs this note.
- Architecture goals 2 and 3 (§1) and ADR-05 are rewritten in NG1; a new ADR-13 records the decision.

---

## Status

| # | Step | Who | Size | Done |
|---|---|---|---|---|
| NG1 | Record the decision in the documents | Claude Code | S | ☑ |
| NG2 | Angular workspace, layout and API client | Claude Code | M | ☑ |
| NG3 | Sign-in with MSAL | Claude Code | M | ☑ |
| NG4 | Collection, item details and people | Claude Code | L | ☑ |
| NG5 | Add item, photo capture and duplicate check | Claude Code | L | ☑ |
| NG6 | Landing page, PWA and service worker hand-over | Claude Code | M | ☑ |
| NG7 | Screen tests (Playwright) | Claude Code | M | ☑ |
| NG8 | Build and deploy the Angular app | Claude Code | S | ☐ (committed, not pushed; ticked after NG9) |
| NG9 | Release and acceptance test | You | S | ☐ |
| NG10 | Remove the Blazor projects | Claude Code | S | ☐ |

Do the steps in this order. Until NG9, production runs the Blazor app and nothing changes for users. Leave **at least a week** between NG9 and NG10, so you can go back quickly if needed.

Ask for a step with: *"Read `CLAUDE.md` and `docs/05-angular-migration-plan.md`, then implement step NG4."* Each Claude Code step ends with the checks under **Done when**, a tick in the table above, and one local commit named `Step NGn: <title>`.

---

## NG1 — Record the decision in the documents (Claude Code)

**Docs:** architecture §1, §4.1, §4.3, §9; requirements NFR-12/13; `CLAUDE.md`

1. Architecture: new **ADR-13** "Angular SPA instead of Blazor WebAssembly" (supersedes ADR-05; native apps through Capacitor). Mark ADR-05 as superseded. Rewrite goals 2 and 3 (§1), the client part of §3, §4.1's recommendation (the "as built" parts are rewritten in the steps that change them), the diagram in §4.2 and the structure in §4.3 (`src/client/` instead of `SugarBags.UI`, `SugarBags.Web`, `SugarBags.Mobile`). Change-log entry.
2. `CLAUDE.md`: list this plan among the documents; conventions for the client (TypeScript strict mode, standalone components, signals, `npm`, licence check for npm packages); the layering rule `UI ← Web` becomes "the client talks to the API over HTTP only".
3. `ideas.md`: the native app ideas mention Capacitor.

**Done when:** the documents describe the target state consistently and the change is committed.

## NG2 — Angular workspace, layout and API client (Claude Code)

**Docs:** architecture §4.1 ("As built"), §7; MVP plan step 15; requirements NFR-06/07

1. New Angular workspace in **`src/client/`** (`ng new`, standalone, zoneless, SCSS or CSS as today, routing, Vitest). Add `bootstrap` (CSS only). `.gitignore` for `node_modules/`, `dist/`, `.angular/`, `.certs/`.
2. **Local HTTPS on port 7100:** `npm start` runs `ng serve --port 7100 --ssl` with the ASP.NET development certificate exported once to `src/client/.certs/` (a script, e.g. `npm run cert`, documented in `README.md`).
3. **Settings:** `environment.ts` (production: API address of the Azure Container App, Entra values) and `environment.development.ts` (`https://localhost:7200`). The values are the non-secret ones in `src/SugarBags.Web/wwwroot/appsettings*.json` today. A `useDevelopmentUser` setting matches the API's `Auth:UseDevelopmentUser` (development only; `npm run start:dev-user`).
4. **Account abstraction** (`AccountService` interface: signed in?, name, sign in, sign out, try automatic sign-in) with the **development-user** implementation only; MSAL comes in NG3.
5. `ApiClient` service with every call in `SugarBagsApiClient.cs`, the same multipart fields (`photo`, `corners` with 5 decimals, `name`, `side`, …) and the **same user messages** for 401, 403 (with account ID), 404, validation errors and "server cannot be reached". `models.ts` mirrors `ApiModels.cs` (enums as string unions, dates as ISO strings).
6. Layout as `MainLayout` and `NavLinks`: app bar, bottom bar with "Collection" and "Add item", moved into the app bar from 768 px. Shared components: `ErrorMessage`, `LoadingIndicator`, `PhotoPlaceholder`, `TierBadge`, `ConfirmDialog`. Global styles from `css/app.css`; the font and icons copied over. Page titles as today (`… · Sugar Bags`) with Angular's `TitleStrategy`.
7. Home page with `GET /api/stats`; a "not found" route.
8. Unit tests (Vitest) for the `ApiClient`'s error messages and form fields.
9. CI: a second job in `ci.yml` (`actions/setup-node`, `npm ci`, lint, test, `ng build`).

**Done when:** with the API in development-user mode, `npm start` serves the app at `https://localhost:7100` and the home page shows the stats; lint, unit tests and the CI job pass; the Blazor app still builds and runs; committed.

## NG3 — Sign-in with MSAL (Claude Code)

**Docs:** architecture §3.1, §4.1 ("Landing page"); MVP plan step 21

1. `@azure/msal-browser` with an own `MsalAccountService` (see Decisions, changed in v0.2).
2. Configuration: external-tenant authority, web client ID, scope `api://<api-client-id>/access_as_user`, **redirect** login, `cacheLocation: localStorage`, `redirectUri: /authentication/login-callback`, `postLogoutRedirectUri: /authentication/logout-callback`, `domainHint` from the settings.
3. The access token goes **only to the API address** (an HTTP interceptor that checks the address). When no token can be had silently, the user is sent to sign in, except after "Sign out" in another tab (then the page reloads) — as `ApiTokenHandler` and `SignInAgain` do now.
4. Port the behaviour of `BrowserAccountActions` exactly: automatic sign-in **once per tab** (`sessionStorage` `sugarbags.autoSignInTried`), not after **Sign out** (`localStorage` `sugarbags.signedOut`) until **Sign in** is pressed; `sugarbags.signedIn` set while signed in (`SignedInHint`) and removed on sign-out; after sign-out the landing page shows.
5. Routes `/sign-in` (sign in, then open the collection), `/authentication/login-callback`, `/authentication/logout-callback`; `SignInPrompt` on pages that need sign-in; the user's name and "Sign out" in the app bar.
6. Unit tests for the once-per-tab and signed-out rules.

**Done when:** locally you can sign in with Google at `https://localhost:7100` (no change in Entra), stay signed in after closing the tab, sign out and see the landing page (or a plain page until NG6), and the API answers as your user; committed.

## NG4 — Collection, item details and people (Claude Code)

**Docs:** architecture §4.1 ("Collection browsing"), §6 (countries, people), §7; MVP plan step 16; requirements FR-07, FR-10…17

1. **Countries:** a test in the .NET test projects writes `CountryList.All()` (code and English name) to `src/client/src/app/countries/countries.json` when asked (e.g. with an environment variable) and otherwise fails if the file differs; a `CountryService` reads it for dropdowns and display.
2. **Collection page:** thumbnail grid with placeholders; 60 items per page loaded as the user scrolls (`IntersectionObserver` directive instead of `InfiniteScroll` + `scroll.js`); `content-visibility` on tiles; lazy thumbnails; name filter after a 300 ms pause; sort; "only without photo"; country filter with counts ("Not set" for none); photo coverage from `/api/stats`.
3. **Returning to the same place:** a `CollectionBrowseState` service keeps filter, sort, loaded items, countries and stats for 10 minutes, and the tile at the top (not a pixel position), as now.
4. **Item page:** cut-out (upright) photo, otherwise the original; tapping opens the original full screen with pinch, wheel, drag and double-tap zoom (a TypeScript port of `zoom.js` as a directive, `PhotoViewer`); edit with the API's limits checked in the form and the API's field errors shown (`ItemFields`, `ItemForm`); **From** with `PersonPicker`; delete with confirmation; delete a photo.
5. **People page:** list with item counts, rename, remove when no items are connected.
6. Unit tests: browse-state expiry and restore, filter debounce, form validation.

**Done when:** against seeded data (`-- seed`), everything above works in a desktop and a phone-sized window, including "back" from an item to the same tile; committed.

## NG5 — Add item, photo capture and duplicate check (Claude Code)

**Docs:** architecture §2.2 Stage 0, §2.4, §4.1 ("Adding an item and the duplicate check"), §5.1; MVP plan step 17; requirements §6.1, FR-20…32, NFR-06

1. **Camera:** a `CameraService` that opens a file input with `accept="image/*" capture="environment"` directly in the tap handler (browsers open pickers only right after a tap).
2. **`PhotoCapture`:** front-side hint; take or choose a photo; a **1024-pixel copy** made in the browser goes to `detect-corners`; four draggable corners with the magnifier above the finger, a crossed shape put in order when let go (port of `corners.js` and `CornerEditor`); "skip photo".
3. **Cut-out in the browser** (port of `photo.js`: perspective warp, long side horizontal, turned clockwise) for the comparison view; the previews show the bag as it stood in the photo (`PhotoPreviews`, `PhotoUrls`, object URLs released when no longer needed).
4. **Add item page** with the steps of today's `AddItem.razor`: photo → name → check (photo **or** name) → results with tier badges and "Matched by name only — no photo" → **comparison** with linked zoom (`CompareView`; details instead of a photo for name-only candidates) → decision recorded at once → details → save with `checkId` (or with photo and corners when saved without a check).
5. **Several photos:** further photos on the details step, uploaded one by one after the item is saved; when one fails the item stays saved and the page offers to retry the rest.
6. **Add photo** on the item page with `PhotoCapture` (side optional).
7. Unit tests for the geometry (corner order, warp size and orientation) against the same examples as the server where possible.

**Done when:** locally, with test photos from `testdata/`: a known bag is shown as a candidate, an unknown bag shows "No similar item found in your collection.", a name-only check works, a new item with three photos is saved, and the flow works one-handed in a phone-sized window in under 30 seconds (NFR-06); committed.

## NG6 — Landing page, PWA and service worker hand-over (Claude Code)

**Docs:** architecture §4.1 ("Landing page"), §8.3; `04-domain-plan.md`

1. Move the landing page from `src/SugarBags.Web/wwwroot/index.html` into the Angular `index.html` unchanged (texts, `h1`, JSON-LD, `canonical`, Open Graph), with `landing.css`, the fonts, icons, `robots.txt`, `sitemap.xml` and `manifest.webmanifest` in `public/`.
2. `boot.js` keeps choosing; `main.ts` calls `bootstrapApplication` only when the page has the `app` class, so guests download no app code beyond the small boot script (check the network tab). *As built (v0.4):* `main.ts` imports the app (`start.ts`) dynamically, so the app is a separate chunk and guests load only a ~100-byte `main.js`; critical-CSS inlining is off (`inlineCritical: false`) so the styles load at once, as with Blazor.
3. `@angular/service-worker` with `ngsw-config.json` (app shell cached; API calls and photo links **never** cached), registered only for the app.
4. **Clean-up worker** at `/service-worker.js`: on install and activate it deletes the `offline-cache-*` caches, unregisters itself and reloads its open pages, so installed Blazor apps switch to Angular at their next start. It stays until NG10 plus a few months.
5. `staticwebapp.config.json` in `public/`: navigation fallback to `index.html` with exclusions for the Angular output (hashed `*.js`, `*.css`, `media/`, `ngsw*.json`, `ngsw-worker.js`), `no-cache` for `index.html`, `service-worker.js`, `ngsw-worker.js` and `ngsw.json`.

**Done when:** a production build served locally (e.g. `npx http-server dist/client/browser` or the SWA CLI) shows the landing page to a guest without loading the app, starts the app after sign-in, Chrome offers "Install app", and a browser with the **Blazor** service worker installed switches to the Angular app after one reload (tested by running the Blazor build first); committed.

## NG7 — Screen tests (Playwright) (Claude Code)

**Docs:** this plan; `ideas.md` ("Automated tests for the screens")

1. Playwright in `src/client/e2e/`, against `npm run start:dev-user` and the local API in development-user mode (Docker running, `-- seed` not required: the tests create their own items and delete them).
2. Tests: home shows stats; browse, filter and open an item; edit and delete an item; add an item with a test photo, check, decide "new", save; name-only check; people rename. Desktop and a phone viewport.
3. `README.md`: how to run them. Not yet in CI (it needs the API, model and database there; recorded in `ideas.md`).

**Done when:** `npm run e2e` passes locally twice in a row; `ideas.md` updated; committed.

## NG8 — Build and deploy the Angular app (Claude Code)

**Docs:** architecture §8.3; MVP plan step 24

1. `deploy-web.yml`: after the tests, `npm ci` and `ng build` (production) in `src/client/`, then upload `src/client/dist/client/browser` with the same `Azure/static-web-apps-deploy` action and secret. The .NET publish of `SugarBags.Web` is removed from this workflow (the project still builds in CI until NG10).
2. Also run the workflow when files under `src/client/` change (it already runs on every push to `main`).
3. Update `README.md` ("Run locally": `npm start` replaces `dotnet run --project src/SugarBags.Web`), `CLAUDE.md` (common commands) and architecture §4.1 "As built" and §8.3. Change-log entry.
4. Write down how to go back: revert this commit and push; the Blazor app is published again by the old workflow.

**Done when:** the workflow file is valid (`actionlint` or a dry run on a branch), a local production build passes, the documents are updated, and the change is committed. **Do not push**: NG9 does that.

## NG9 — Release and acceptance test (You)

1. `git push`. Watch **Deploy Web** in GitHub Actions until it is green.
2. **Desktop, private window:** `https://sucrology.app` shows the landing page; **Sign in** with Google; the collection appears.
3. Open a page address directly, e.g. `https://sucrology.app/collection`, and press reload.
4. Add a test item with a photo, run a check, compare, decide, save with a second photo; edit it; delete it.
5. **Sign out** → landing page; sign in again.
6. **Phone with the installed app:** open it once, close it, open it again. It should show the Angular app (the clean-up worker has run). If it still shows the old app, remove and reinstall it from `https://sucrology.app`. Allow the camera again if asked.
7. Do the add-item flow on the phone, one-handed.
8. Check that nothing looks different from the Blazor app: the screens, texts, colours and layout.

**Done when:** everything works on desktop and phone. Tell Claude Code so it can tick NG8 and NG9.

**If something goes wrong:** `git revert <NG8 commit>` and `git push` puts the Blazor app back within minutes. Sign-in, data and photos are not affected either way.

## NG10 — Remove the Blazor projects (Claude Code)

**After at least a week of using the Angular app.**

1. Delete `src/SugarBags.UI/` and `src/SugarBags.Web/`, remove them from the solution, and remove packages only they used from `Directory.Packages.props` (`Microsoft.AspNetCore.Components.*`, `Microsoft.Authentication.WebAssembly.Msal`, …).
2. `SugarBags.Countries` stays (API validation and the client's `countries.json`).
3. Documents: architecture §4.1 and §4.3 without the Blazor projects, `CLAUDE.md`, `README.md`, MVP plan note at steps 15–17 ("replaced by `05-angular-migration-plan.md`"); change-log entries.
4. `dotnet build`, `dotnet test`, `npm test` and `ng build` pass.

**Done when:** no Blazor code is left, everything builds and tests pass, and the change is committed.

---

## Parity checklist (Blazor → Angular)

Every row must work in Angular before NG8.

| Blazor today | Angular | Step |
|---|---|---|
| `Program.cs`, `appsettings*.json` | `app.config.ts`, `environment*.ts` | NG2 |
| `SugarBagsApiClient`, `ApiModels`, `ApiException` | `ApiClient`, `models.ts`, `ApiError` | NG2 |
| `MainLayout`, `NavLinks`, `Routes`, `NotFound` | layout component, `app.routes.ts` | NG2 |
| `ErrorMessage`, `LoadingIndicator`, `PhotoPlaceholder`, `TierBadge`, `ConfirmDialog` | shared components | NG2 |
| `Home` | home page | NG2 |
| `SignIn.cs` (`BrowserAccountActions`, `ApiTokenHandler`, `DevelopmentSignIn`), `IAccountActions` | `AccountService` (MSAL and development user), `apiTokenInterceptor` | NG2, NG3 |
| `Authentication.razor`, `SignInPage`, `SignedInHint`, `SignInPrompt` | callback routes, `/sign-in`, signed-in hint, sign-in prompt | NG3 |
| `Collection`, `InfiniteScroll`, `scroll.js`, `CollectionBrowseState` | collection page, scroll directive, browse-state service | NG4 |
| `ItemDetail`, `ItemFields`, `ItemForm`, `PersonPicker`, `PhotoViewer`, `zoom.js` | item page, item form, person picker, photo viewer, zoom directive | NG4 |
| `People` | people page | NG4 |
| `CountryList` (C#) | `countries.json` + `CountryService` | NG4 |
| `ICameraService`, `BrowserCameraService`, `camera.js` | `CameraService` | NG5 |
| `PhotoCapture`, `CornerEditor`, `corners.js` | photo capture, corner editor | NG5 |
| `photo.js`, `PhotoPreviews`, `PhotoUrls`, `CapturedBag` | cut-out service, preview handling | NG5 |
| `AddItem`, `CompareView` | add-item page, compare view | NG5 |
| `index.html` landing, `landing.css`, `boot.js`, fonts, icons, manifest, `robots.txt`, `sitemap.xml` | Angular `index.html`, `public/` | NG6 |
| `service-worker*.js`, `staticwebapp.config.json` | Angular service worker, clean-up worker, new SWA config | NG6 |

## Risks

| Risk | Mitigation |
|---|---|
| Installed apps keep the cached Blazor app | Clean-up worker at the old address (NG6), tested before release; reinstall as the fallback (NG9) |
| An MSAL update changes its redirect handling | `msal-browser` is pinned to an exact version; update it on purpose and test sign-in |
| Users have to sign in again (different cache entries) | Accepted: one sign-in, Google usually remembers the account |
| Behaviour lost in translation (scroll restore, linked zoom, corner magnifier, retries) | Parity checklist above; screen tests (NG7); acceptance test on a real phone (NG9) |
| Corner or cut-out geometry differs slightly from the Blazor version | Unit tests with fixed examples (NG5); the server's matching does not depend on the browser's cut-out, only the comparison view does |
| The landing page gets heavier and loses search ranking | `main.ts` does not start Angular for guests; check the network tab and Search Console after NG9 |
| Native-app reuse through MAUI is lost | Capacitor as the planned route (ADR-13) |

## Not included

- Changes to the API, database or Azure resources.
- New features or a redesign: the screens stay as they are. Ideas such as dark mode, a Polish version or new display forms come after the migration (Angular's i18n can help with the Polish version).
- Screen tests in CI (recorded in `ideas.md` in NG7).
- A native app (Capacitor).
