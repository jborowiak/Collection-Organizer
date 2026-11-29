# Sugar Bag Collection Organizer — Version 2 Plan and Open Points

| | |
|---|---|
| **Document** | Everything saved for after the MVP: Version 2 features, requirements not built yet, known weak points |
| **Version** | 0.1 |
| **Related** | `01-requirements.md` (v0.5), `02-architecture.md` (v0.23), `03-mvp-plan.md` (v1.11) |
| **Location in repo** | `docs/04-v2-plan.md` |

### Change log

| Version | Changes |
|---|---|
| 0.1 | Created 2026-11-29. Takes over the sections "For later", "After the MVP" and "Version 2" from the MVP plan, and lists requirements the MVP does not cover. |

---

## How to use this document

Nothing here is a numbered step yet, and the MVP plan does not depend on it. To work on a topic, ask Claude Code to turn it into a step first ("make a step for browsing by country"), in the same format as the MVP plan. Measure every change to the matching with the evaluation tool (`tools/SugarBags.Eval`).

---

## 1. Check before adding the real collection

These touch the first release (MVP plan, step 26).

| Topic | Why | Ideas | State |
|---|---|---|---|
| **Photo backup** | NFR-09 asks for daily backups of database **and photos**; only the database is backed up. Photos are stored three times in one data centre, which does not help against deleting or overwriting them. | Blob soft delete (cheap, a few lines in `infra/main.bicep`), or a scheduled copy to a second storage account. | Soft delete **declined for now** (2026-11-29). Until then, keep the original photos elsewhere. |
| **Speed** | NFR-03 asks for a check within 3 s. In the container limited to 2 processors, on the development computer, checks sent with corners took up to 3.1 s with only 104 items; with 10,000 items on a 16-processor computer the 95th percentile was 2.5 s without corners. Azure's processors are likely slower. | Limit the threads of ONNX Runtime and OpenCV to the container's processors; more processors; faster corner detection; verify fewer candidates. | Measure at the acceptance test |
| **Hidden correct bags** | The user sees the correct bag in the top five in 92.3% of test checks (automatic corners), below the 95% of NFR-01: some correct matches score under the "Weak match" limit. With hand-corrected corners it was 97.1%. | Better corner detection; a lower limit (shows more results for unknown bags too). | Watch how often corners need dragging |
| **Name match on a bag with a photo** | An exact name adds at most 0.10 to a photo comparison, so such an item can be hidden while one without a photo is shown (architecture §2.4). | Never score a visual candidate below its name-only result, capped at "Similar". | Open |

---

## 2. Version 2 features

Requirements phase 2.

| Requirement | What | State |
|---|---|---|
| Native Android app | MAUI Blazor Hybrid app replacing the PWA, reusing `SugarBags.UI` (architecture §4.1). | To do |
| FR-27 | "Copies owned" counter (spares for trading). | To do (the column exists in the database) |
| FR-08 | Optional **From** field: the person the bag came from (different from *source*, where it was found). | To do: new column `ITEM.GivenBy` (migration), API fields, edit form, item page. |
| FR-17 | **Browse by country**: list of countries with item counts; choosing one shows its items, with the other filters still usable. Later by other properties (brand, year acquired, from). | To do: country filter in `GET /api/items` and a list of countries with counts in the API; a "Countries" view in the UI. Choose countries from a list (with the ones already used suggested), and tidy up existing spellings once, so one country is not split. The country stays optional ("Not set" in the list); items without one are a group of their own ("No country") in the country view. |
| FR-03 | Optional **country** of an item. | Already in the MVP: stored, editable on the item page and in the add flow. FR-17 needs it entered consistently. |
| FR-01 | Optional **description** of an item. | Already in the MVP: stored, editable, and shown in the comparison of the duplicate check. |

---

## 3. Requirements the MVP does not cover

Not assigned to Version 2; decide when planning it.

| Requirement | Priority | What is missing |
|---|---|---|
| FR-05 | Could | Deleted items are kept in the database, but cannot be restored in the app and are never removed after 30 days. |
| FR-13 | Should | Filtering by brand, country and tags (sorting works). |
| FR-15 | Should | "Search by photo" on the collection page. The API has it (`POST /api/search/by-photo`); there is no screen. |
| FR-28 | Could | Attaching the new photo to the existing item after "It's a duplicate". A photo can be added on the item page. |
| FR-33 | Could | Reading the text on the bag (OCR) as an extra matching signal. |
| FR-40..42 | Could | Bulk upload, splitting a scanned sheet, import and export. |

---

## 4. Known weak points

### 4.1 Matching

| Topic | Why | Ideas, not yet tried | Revisit |
|---|---|---|---|
| **Colour comparison** | SIFT works on grey values, so bags with the same print in different colours get many inliers. This forced the strict "Very likely the same" limits, which only 59% of correct bags reach. | Compare colours of the two crops after aligning them with the homography; then refit the limits. | When look-alikes are confusing in real use |
| **Corner detection** | Bad crops are the main cause of missed bags: with hand-marked corners Recall@1 rises from 92.3% to 98.1% and Recall@5 from 95.2% to 100% (counting hidden candidates). Uneven lighting misleads the current method, mostly on thin sticks. | A pre-trained segmentation model (check its licence, NFR-12); `testdata/corners.json` gives corners to compare against. | After using the app with real bags |
| **Thresholds from real decisions** | The limits were fitted on a small test set without names. Every decision is logged. | After a few hundred decisions, fit weights and limits (architecture §2.2, "Learning from decisions"). | Phase 1.1 |
| **Better local features** | SIFT struggles with glossy or crumpled bags. | SuperPoint + LightGlue via ONNX (architecture §2.2; check licences). | If verification misses real duplicates |

### 4.2 App and operations

| Topic | Why | Ideas, not yet tried | Revisit |
|---|---|---|---|
| **Photo side when saving from a check** | `POST /api/items` with `checkId` ignores `side`, so the first photo of an item added through the check has no side. | Accept `side` together with `checkId`, and show the side choice in the details form. | When sides start to matter (they are optional) |
| **Telemetry** | Application Insights exists but receives nothing from the app; only container logs are kept. | Add the OpenTelemetry package for Azure Monitor (check its licence, NFR-12). | When something on the deployed app is hard to diagnose |
| **Automated tests for the screens** | The UI was checked by hand and with throw-away browser scripts; nothing repeats those checks. | Component tests and a few browser tests in CI. | Before larger UI changes |

### 4.3 Security

| Topic | Why | Ideas, not yet tried | Revisit |
|---|---|---|---|
| **Sign-up is still open** | Anyone can create an account in the Entra tenant. The API refuses it (only listed accounts), but it appears in the tenant. | Remove the email sign-up option in the user flow, or switch sign-up off through Microsoft Graph. | If unknown accounts appear |
| **Content Security Policy** | Sign-in tokens are kept in the browser's session storage; a script injected into the page could read them. | A policy in `staticwebapp.config.json` that allows only the app's own scripts. | Before inviting others |

### 4.4 Many users

The MVP is for a single user. Every item has an owner and sign-in exists, but the setup is sized for one person. Revisit these **before inviting others**, in the likely order of need. Also: the Google consent screen must be published, and the accounts added to the API's allowed list (or that rule changed).

| Topic | Why | Ideas, not yet tried | Revisit |
|---|---|---|---|
| **Database capacity** | Neon Free's 0.5 GB storage and 100 compute-hours a month are shared by all users (architecture §8.1). | A paid Neon plan or Azure Database for PostgreSQL (the §8.1 fallback); check current prices first. | Before inviting others, then by watching `/api/stats` and Neon's usage page |
| **More API instances** | The MVP allows one replica, because the API applies migrations at startup. Checks that run at the same time share its processor, so they get slower. | Apply migrations in a separate deployment step, then raise the replica limit; give the container more processor power. | When checks get slow with several people using the app |
| **Separate indexing worker** | Photo indexing runs inside the API process, so many uploads slow down checks. | Run `SugarBags.Worker` as its own container that reads the same queue. | Together with more API instances |

---

## 5. Later phases

| Phase | Content (requirements §8) |
|---|---|
| 1.1 — Accuracy | Tuning from logged decisions, OCR, front/back matching improvements |
| 2 — Native Android | Section 2 above |
| 3 — iOS and beyond | iOS app; possibly several users, public profiles, other collectibles; import and export re-evaluated |
