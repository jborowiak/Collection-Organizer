# Sugar Bag Collection Organizer — Architecture

| | |
|---|---|
| **Document** | Solution Architecture |
| **Version** | 0.37 (draft) |
| **Status** | For review |
| **Related** | `01-requirements.md` (v0.3) |

### Change log

| Version | Changes |
|---|---|
| 0.1 | Initial draft. |
| 0.2 | Aligned with requirements v0.2: photos optional on items, photo side optional, name-only duplicate check (§2.4), PWA as the Android client for MVP with native MAUI app in Phase 2, bulk import and export removed from MVP/roadmap, "copies owned" marked post-MVP. Updated sequences, data model, API, ADRs (new ADR-08), risks and build order. |
| 0.3 | Added the "photograph the front side first" hint in the add-item screen (§2.2 Stage 0, build order). |
| 0.4 | Database hosting: **Neon Free for the MVP, Azure Database for PostgreSQL as paid fallback** (new §8.1, ADR-09). Nightly `pg_dump` backup job to Blob Storage, no HNSW index in the MVP, database-size monitoring. Cost estimate rewritten from checked pricing (now includes Container Registry). New risks, updated build order. |
| 0.5 | Container images stored in **GitHub Container Registry (ghcr.io)** instead of Azure Container Registry (new §8.2, ADR-10). Cost estimate updated: MVP ~1–3 USD/month. |
| 0.6 | Repository confirmed **public**: the "to be confirmed" in §8.2 is resolved; the public ghcr.io image is the chosen setup. |
| 0.7 | Colour-separation corner detection (OpenCV GrabCut) added as an alternative under evaluation (§2.2 Stage 0), after edge-based detection often cropped the background on the test set. No default chosen yet. |
| 0.8 | Colour separation (GrabCut) **replaces** edge-based corner detection, and flattened crops are turned so that the long side is horizontal (§2.2 Stage 0). |
| 0.9 | Measured matching accuracy with hand-marked corners: cropping is the main limit on retrieval accuracy (§2.2 Stage 0). |
| 0.10 | Verification and score fusion implemented and measured. "Very likely the same" limits raised to inliers ≥ 144 or score ≥ 0.86 (§2.2 Stage 3); details of verification, scoring and name-only levels written down (§2.2 Stages 2–3, §2.4); colour blindness of the verification recorded as a limitation. |
| 0.11 | **Step 8, 2026-11-28: GO.** The algorithm is good enough to build the app on. Final evaluation (104 bags, 18 unknown bags, automatic corners, no names): Recall@1 92.3% (96/104, target ≥ 85%), Recall@5 95.2% (99/104, target ≥ 95%), false "Very likely the same" 0/18 on unknown bags and 2/44 on tricky pairs (target < 5%), check time P95 2.7 s extrapolated to 10,000 items (target ≤ 3 s; database and file loading not included). The stricter "Very likely the same" limits are kept. To revisit later (plan, "For later"): colour comparison, corner detection, speed. |
| 0.12 | Data model implemented: added `ITEM.YearAcquired`, `Source`, `Notes` (FR-03) and `ITEM_PHOTO.Corners`, `CreatedAt`; query filters and the name index expression written down (§6). |
| 0.13 | Catalog API implemented: request formats, limits and error conventions written down, `GET /health` added to the API sketch (§7). |
| 0.14 | Photo indexing implemented: what the normalized image is, retries, re-indexing and the effect of scale-to-zero written down (§5.2). |
| 0.15 | Duplicate check API implemented (§5.3, §7); `DUPLICATE_CHECK.QueryCorners` added; candidates verified in parallel. **Correction to 0.10 and 0.11:** the recall figures included candidates that are not shown; the user-visible Recall@5 is 92.3%, below NFR-01 (§2.2 Stage 3). Name-match weakness recorded (§2.4). |
| 0.16 | Blazor PWA shell implemented: what lives in `SugarBags.UI` and `SugarBags.Web`, the settings `Api:BaseUrl` and `Cors:AllowedOrigins`, and the mobile-first layout written down (§4.1). |
| 0.17 | Collection browsing UI implemented: paging, filter delay, returning to the same place, photo zoom (§4.1). |
| 0.18 | Add-item flow and duplicate check UI implemented: corners found on a small copy, check sent with corners, cut-out made in the browser, decisions recorded at once; the photo side cannot yet be set when saving from a check (§4.1). |
| 0.19 | Phase 2 in the build order (§11) extended by the "From" field and browsing by country (requirements v0.4, FR-08, FR-17). |
| 0.20 | Sign-in implemented and written down (§3.1): OpenID Connect with PKCE, token checks, **only listed accounts may use the app** (`Auth:AllowedAccountIds`), user creation on first sign-in, development switch. |
| 0.21 | Infrastructure as code written (plan step 22). Deployment decisions recorded (new §8.3, ADR-11, ADR-12): backups go to an **Azure Files share**, not Blob Storage; **Container Apps secrets** instead of Key Vault; one replica with startup migrations; managed identity for storage; local Docker development; Static Web App in East US 2. Photos have no backup yet; no telemetry is sent yet. |
| 0.22 | Container image and CI/CD implemented (plan step 24): headless OpenCV package for Linux, image details and measurements in the container written down (§8.2). |
| 0.23 | Open points moved from the MVP plan to the new `04-v2-plan.md`; reference in §8.3 updated. |
| 0.24 | `04-v2-plan.md` replaced by the short list `ideas.md`; reference in §8.3 updated. |
| 0.25 | Requirements v0.6: `ITEM.Brand`, `Source`, `Notes` removed (their data is dropped by the migration); new table `PERSON` (id and name) and `ITEM.FromPersonId`; people endpoints (§6, §7). |
| 0.26 | People belong to a user: `PERSON.OwnerId`, ownership filter, names unique per user (§6). |
| 0.27 | Requirements v0.8: `ITEM.DeletedAt`, `CopiesOwned` and `OcrText` removed; deleting an item is permanent and removes its files. Text recognition (OCR) is no longer planned: wherever this document still mentions it, it describes an idea only. |
| 0.28 | Staying signed in (§3.1): the sign-in is kept in `localStorage`, and the web app starts signing in by itself. |
| 0.29 | Several photos for a new item (§4.1). |
| 0.30 | Own domain `sucrology.app` for the web app (§8.3, `04-domain-plan.md`): the API allows it besides the Azure address. |
| 0.31 | The API now sends telemetry to Application Insights; what is and is not covered is written down (§8.3). |
| 0.31 | Bags are shown in the orientation they were photographed in; only matching and the comparison view use the horizontal cut-out. New `ITEM_PHOTO.UprightBlob` (§2.2 Stage 0, §4.1, §5.2, §6). |
| 0.32 | Landing page for guests at `sucrology.app` (§4.1, "Landing page"): plain HTML in `index.html` that search engines can read; the app starts only for a browser that has signed in before, or on any other address. New `/sign-in` address; after signing out the landing page shows. A user who is not signed in is no longer sent to sign in automatically at `/` in a browser where nobody has signed in yet (§3.1). |
| 0.33 | Country is chosen from a list (§6): `ITEM.Country` replaced by `ITEM.CountryCode` (ISO 3166-1 alpha-2); new project `SugarBags.Countries` with the list and English names, used by the API (validation) and the UI (dropdowns, display), prepared for translations; `GET /api/countries`, `country` filter on `GET /api/items` (§7). Existing country text was dropped in the migration. |
| 0.34 | **Angular instead of Blazor** for the web app (new ADR-13, supersedes ADR-05; `05-angular-migration-plan.md`): goals (§1), client (§3, §4.1–4.3) and build order (§11) describe an Angular 22 single-page app in `src/client/` with the same screens and behaviour; a native app later wraps it with Capacitor instead of MAUI Blazor Hybrid. The "as built" notes in §4.1 still describe the Blazor app until the migration steps replace them. |
| 0.35 | The Angular app is built and deployed (migration step NG8): §4.1 "as built" and "Landing page" describe it (environments, `CameraService`, the app as a separate chunk for signed-in browsers only, Angular service worker and the clean-up worker for installed Blazor apps); §8.3 describes the web deployment and how to go back to Blazor until NG10. |
| 0.36 | **English and Polish** (requirements FR-60, new ADR-14, `06-polish-language-plan.md`): runtime translation with Transloco, language chosen from the saved choice or the browser's languages (§4.1 "Languages"); the API's error messages get stable codes that the client translates (§7, `UserMessage`). |
| 0.37 | The landing page in Polish (§4.1 "Landing page"): `boot.js` chooses the language, a Polish guest gets the texts from `js/landing-pl.js`, `EN` / `PL` switcher in the landing header; page titles translated (`TranslatedTitle`). The PWA manifest stays in English (name is the brand). |

---

## 1. Architecture Goals

1. **Accurate duplicate detection** on real phone photos (the product's reason to exist).
2. **C# / .NET for the backend**; ML behind interfaces so it can be swapped. The web client is TypeScript (Angular, ADR-13).
3. **One UI codebase** for web, Android and iOS: a PWA in the MVP, native apps later by wrapping the same app (Capacitor).
4. **Photos are optional**: every feature must work for items with no photo (falling back to name matching).
5. **Cheap to run** on Azure at hobby scale; able to grow into a multi-user product.
6. **Simple first**: a modular monolith, not microservices.

---

## 2. Duplicate Detection Algorithm (core)

### 2.1 Options considered

| Approach | How it works | Strengths | Weaknesses | Verdict |
|---|---|---|---|---|
| **Perceptual hash** (pHash/dHash) | 64-bit fingerprint of a downscaled image | Tiny, very fast | Breaks with different angle, background, lighting — only finds near-identical *files* | ❌ Not sufficient alone |
| **Colour histograms** | Compare colour distributions | Trivial | Many bags share colour schemes | ❌ |
| **Local features + geometric verification** (SIFT / ORB / AKAZE + RANSAC) | Find distinctive points in both images and check they align via a homography | Excellent for **flat printed objects**; detects tiny design differences; robust to rotation/perspective | Too slow to compare against every item; weaker on crumpled/glossy bags | ✅ As **re-ranker** |
| **Deep global embeddings** (DINOv2, CLIP, SigLIP) | Neural network turns each image into a vector; nearest vectors = most similar images | Robust to lighting/background/angle; fast search over thousands of items | May rank "same brand, different design" too close | ✅ As **retriever** |
| **OCR text matching** | Read printed text, compare strings | Strong signal for brand/venue names | Stylized fonts, small text, OCR errors | ✅ As **supporting signal** |
| **Managed API** (Azure AI Vision multimodal embeddings) | Cloud service returns image vectors | No model hosting | Per-call cost, regional availability, vendor lock-in | ⚪ Alternative to self-hosted embeddings |

### 2.2 Recommendation: a hybrid "retrieve → verify → fuse" pipeline

This is the standard approach used in large-scale image retrieval (landmark recognition, product search): a fast global search to shortlist candidates, then precise but expensive verification on the shortlist.

```mermaid
flowchart LR
    subgraph S0["Stage 0 — Normalize"]
        P0[Photo] --> P1[Crop & perspective fix<br/>4-corner detection + user adjust]
        P1 --> P2[Resize, auto-orient,<br/>light normalization]
    end

    subgraph S1["Stage 1 — Retrieve (fast, all items)"]
        E1[DINOv2 embedding<br/>384-dim vector]
        E1 --> V1[Vector search<br/>cosine, top 50]
        N1[Name / OCR text] --> T1[Fuzzy text search<br/>trigram, top 20]
    end

    subgraph S2["Stage 2 — Verify (precise, shortlist)"]
        G1[SIFT keypoints<br/>+ ratio test]
        G1 --> G2[RANSAC homography<br/>count inliers]
    end

    subgraph S3["Stage 3 — Fuse & decide"]
        F1[Weighted score] --> F2[Confidence tiers]
        F2 --> F3[Top 10 to user]
    end

    P2 --> E1
    P2 --> G1
    V1 --> U[Union of candidates]
    T1 --> U
    U --> G1
    G2 --> F1
    V1 -.visual score.-> F1
    T1 -.text score.-> F1
```

#### Stage 0 — Normalization (biggest single accuracy win)
- Most error comes from **background and perspective**, not from the matching algorithm. Isolating the bag first matters more than picking the "best" model.
- Sugar bags are flat and mostly rectangular → **separate the bag from the background by colour** (OpenCV `GrabCut`, assuming the bag stays clear of the photo's margin), fit four corners around it and perspective-warp it to a flat rectangle (`FindContours`, `ApproxPolyDP`, `WarpPerspective`). The flattened crop is turned so that its long side is horizontal; this is for matching and comparing only, elsewhere the bag is shown as it was photographed (§5.2). The earlier edge-based document-scanner method often cropped the background: on the first test set (104 pairs, embeddings only) it reached Recall@1 54.8% / Recall@5 65.4%, no cropping 51.0% / 77.9%, colour separation 75.0% / 83.7%. Drawback: speed (median about 1.1 s, P95 about 4 s per photo), which matters for NFR-03.
- **How much cropping limits accuracy** (104 pairs, embeddings only): with the corners of both photos set by hand for the 26 queries that failed automatically (52 photos, the rest left automatic), Recall@1 rose from 75.0% to 96.2% and Recall@5 from 84.6% to 100%. This is optimistic for automatic use, because only failures were corrected. It shows that the embeddings meet the targets on this set when the crop is right, so better detection and the user's corner adjustment matter more than a larger model.
- Show the detected corners in the UI and let the user drag them if wrong (FR-21). Store both the original and the normalized image.
- Normalize: max side 1024 px, fix EXIF rotation, mild contrast normalization (CLAHE).
- Rotation: a bag may be photographed upside down. At indexing time, store embeddings for the image rotated **0° and 180°** (and 90°/270° for square bags); take the best score. Cheap and effective.
- **Front side first (UI hint):** the add-item and check screens show the hint *"Photograph the front side of the bag"* above the camera button. Visual matching works best when every item's first photo shows the same side. The hint is guidance only; the side tag stays optional and nothing is enforced.

#### Stage 1 — Candidate retrieval
- **Model: DINOv2 ViT-S/14** (Meta, Apache-2.0 license, 384-dim output). DINOv2 is trained self-supervised and is notably better than CLIP at *instance-level* similarity ("this exact object") rather than *semantic* similarity ("a sugar packet"). Upgrade to ViT-B/14 (768-dim) if the spike shows it's needed.
- Run via **ONNX Runtime in .NET** (model exported to ONNX; community exports exist on Hugging Face, or export with `optimum`). CPU inference is roughly 100–300 ms per image — fine for this use case.
- Preprocessing: resize/center to 224×224, ImageNet mean/std normalization; take the CLS token, **L2-normalize**.
- Search: cosine similarity, top 50, across **all photos of every item**, whether or not they are tagged with a side (best match per item wins). At 10k items × 4 rotations × 2 photos ≈ 80k vectors × 384 floats ≈ 120 MB — can be brute-forced in milliseconds; a vector index (pgvector HNSW) is only an optimization. **The MVP does not create one**: it is not needed at this size, and the index would use extra storage on the 0.5 GB Neon Free limit (§8.1).
- In parallel: **fuzzy name search** (PostgreSQL `pg_trgm` trigram similarity + `unaccent`) on the entered name.

#### Stage 2 — Geometric verification (re-ranking)
- For each shortlisted candidate: **SIFT** keypoints (patent expired 2020, in OpenCV main) → k-NN matching with Lowe's ratio test (0.75) → `FindHomography` with RANSAC → **number of inliers**.
- Same printed design → typically dozens to hundreds of consistent inliers. Similar-but-different design → few, inconsistent matches. This is what separates "Café Nero #3" from "Café Nero #4".
- Precompute and store keypoints/descriptors for every collection photo (so only the query image is processed at check time). Limit to ~1,000 keypoints per image.
- Verification runs on the **flattened crop**, so that the table around the bag cannot produce matches. Each keypoint of the candidate is used for at most one match, and a mirrored or collapsed homography counts as no match. An item with several photos counts with its best one.
- Cost, measured on a 16-processor computer: about 11 ms per candidate (P95 18 ms), so 50 candidates take about 0.5 s (P95 0.9 s). A keypoint file is about 120 KB per photo.
- **Limitation: SIFT works on grey values.** Bags that share logo and text and differ mainly in colour or one word get many inliers (up to 171 on the first test set; the correct bag typically gets about 200).
- Future upgrade path: **SuperPoint + LightGlue** (learned features, better on glossy/crumpled bags), also runnable via ONNX.

#### Stage 3 — Score fusion & confidence tiers
Starting point (to be calibrated on the test set from requirements §7):

```
visual    = cosine similarity (best over rotations/sides), limited to 0..1
geometric = min(inliers / 50, 1.0)
text      = trigram similarity of name/OCR, 0..1 (0 if no name entered)

score = 0.45 * visual + 0.45 * geometric + 0.10 * text
```

This formula applies when **both** the query and the candidate have a photo. The other combinations are covered in §2.4.

| Tier | Initial rule | UI label |
|---|---|---|
| High | inliers ≥ 144 **or** score ≥ 0.86 | 🟢 Very likely the same |
| Medium | score 0.60–0.86 | 🟡 Similar — please compare |
| Low | score 0.45–0.60 | ⚪ Weak match |
| — | below 0.45 | not shown |

All weights and limits are configurable (`DuplicateDetectionOptions`). Without an entered name the text signal is 0, so a score is at most 0.90.

**Measured** (first test set: 104 bags, 18 unknown bags, 22 tricky pairs, automatic corners, no names):

| | Embeddings only | With verification | Target |
|---|---|---|---|
| Recall@1 | 75.0% | 92.3% | ≥ 85% |
| Recall@5 | 84.6% | 95.2% | ≥ 95% |
| False "Very likely the same", unknown bags | — | 0 of 18 | < 5% |
| False "Very likely the same", tricky pairs | — | 2 of 44 | < 5% |

With hand-marked corners for the 52 photos mentioned in Stage 0, Recall@1 is 98.1% and Recall@5 100%. The check takes P95 2.7 s extrapolated to 10,000 items, without database, file loading or the slower processors of the server.

- The first limits (inliers ≥ 40 or score ≥ 0.80) labelled the look-alike "Very likely the same" in 17 of 44 tricky queries (38.6%). The raised limits meet the target, but only 59% of the correct bags are now "Very likely the same" (before: 88%); most of the others show as "Similar".
- The limits were fitted to the same photos they were measured on, with little margin, and **without names**. A matching name adds up to 0.10 and can lift a look-alike over the score limit. Check both again with more data.
- The other weights and limits keep their starting values: no other score formula ranked clearly better.
- **Correction (v0.15): the Recall@1 and Recall@5 above count the ranking, including candidates below the "Weak match" limit, which the user never sees.** Counting only what is shown, the same run gives 91.3% first (95 of 104) and **92.3% in the top five (96 of 104), below the 95% of NFR-01**. The duplicate-check API gives exactly these figures on this test set. Unknown bags show no result at all (0 of 18). A lower limit would show more correct bags and also more results for unknown bags.

> **Principle:** the algorithm optimizes for *recall* (never miss a real duplicate); the side-by-side comparison lets the human handle precision. A false "similar" costs the user two seconds; a missed duplicate defeats the app's purpose.

#### Learning from decisions
Every confirm/decline is stored (`DuplicateCheckDecision`). After a few hundred decisions, fit the weights and thresholds with a simple logistic regression — no deep learning required. Later, the logged pairs could fine-tune the embedding model.

### 2.4 Missing photos: matching modes

Photos are optional (requirements FR-01), and many items in the collection will have no photo for a long time because there is no bulk import. The check therefore chooses a **matching mode per query–candidate pair**:

| Query has | Candidate has | Mode | Signals used | Max tier shown |
|---|---|---|---|---|
| Photo | Photo | **Visual** | visual + geometric + text (§2.2 formula) | 🟢 Very likely the same |
| Photo | No photo | **Name only** | text (entered name and, later, OCR text of the query photo) | 🟡 Similar |
| Name only | Photo or no photo | **Name only** | text | 🟡 Similar |
| Neither | — | — | Button disabled (FR-22) | — |

Rules for name-only candidates:
- Score = trigram similarity of the names (with `unaccent`, lowercase); show if ≥ 0.35 (to be calibrated). From the "Similar" limit (0.60) it is "Similar", below it "Weak match".
- **Never** shown as "Very likely the same": a name alone cannot prove the design is identical (same café, different designs is common). The highest tier is "Similar".
- The candidate is labelled **"Matched by name only — no photo"** (FR-32), and the comparison view shows the candidate's placeholder plus its description and metadata instead of a photo.
- Name-only and visual candidates are merged into one list, sorted by score. Visual matches with geometric confirmation are ranked above name-only matches with the same score.
- **Known weakness:** with a query photo, an item that has a photo is judged by the formula, where its name adds at most 0.10. If its picture matches poorly (for example the other side of the bag), it can be hidden even though the name matches exactly, while an item **without** a photo and the same name is shown as "Similar".

```mermaid
flowchart TD
    Q[Check request] --> HP{Query photo?}
    HP -- Yes --> VIS[Visual pipeline §2.2<br/>vs items with photos]
    HP -- Yes --> TXT1[Text search on name / OCR<br/>vs all items]
    HP -- No --> HN{Name entered?}
    HN -- Yes --> TXT2[Text search on name<br/>vs all items]
    HN -- No --> X[Not allowed — button disabled]
    VIS --> M[Merge & rank]
    TXT1 --> M
    TXT2 --> M
    M --> T[Tiers: name-only capped at 'Similar']
```

**Consequence for accuracy:** the NFR-01/NFR-02 targets apply only to items that have a photo. Showing "X % of your collection has photos" in the UI is a simple way to make the remaining blind spot visible and encourage adding photos over time.

### 2.3 Libraries

| Purpose | Library | License | Notes |
|---|---|---|---|
| Model inference | **Microsoft.ML.OnnxRuntime** | MIT | CPU; GPU optional |
| Computer vision | **OpenCvSharp4** | Apache-2.0 | Preferred over Emgu CV, which is **GPL/commercial dual-licensed** |
| Image loading/resizing | **SixLabors.ImageSharp** | Six Labors Split License | Check terms if revenue grows; OpenCvSharp can cover this too |
| Vectors in EF Core | **Pgvector.EntityFrameworkCore** | MIT | |
| Embedding model | **DINOv2 ViT-S/14** | Apache-2.0 | |
| OCR (phase 1.1) | Azure AI Vision Read / Tesseract | Commercial API / Apache-2.0 | Free tier of Azure OCR likely enough |

---

## 3. System Context

```mermaid
flowchart TB
    U((Collector))
    subgraph APP["Sugar Bag Organizer"]
        W[Web app / PWA<br/>MVP, incl. Android]
        M[Native Android & iOS apps<br/>Phase 2 / 3]
        API[Backend API]
    end
    IDP[Microsoft Entra External ID<br/>sign-in]
    OCR[Azure AI Vision OCR<br/>optional]

    U --> W
    U --> M
    W --> API
    M --> API
    W -.auth.-> IDP
    M -.auth.-> IDP
    API -.-> OCR
```

### 3.1 Sign-in (plan step 21)

- **Protocol:** OpenID Connect, authorization code flow with PKCE. The web app signs the user in with MSAL against the Entra **external** tenant (redirect, not popup) and sends `domain_hint=Google`, which goes straight to Google (`AzureAd:DomainHint`; empty lets the tenant ask).
- **Staying signed in:** MSAL keeps the sign-in in the browser's `localStorage`, so it survives closing the tab. It encrypts it with a key in a session cookie unless the user chose "Stay signed in", so after closing the whole browser it is usually gone. A user who is not signed in is then sent to sign in **automatically** (except at `/` in a browser where nobody has signed in yet: that shows the landing page, §4.1), which needs no typing while Entra or Google still remember them. This happens once per tab (no loops after a failure) and not after **Sign out**, until the user presses **Sign in**. Microsoft limits a browser app's refresh token to 24 hours. Trade-off: tokens stay on the device longer than with session storage; on a shared device, sign out of the app and of Google.
- **API:** `Microsoft.Identity.Web` validates the access token (signature, issuer, audience = API app, expiry) and requires the scope `access_as_user`. Every `/api/*` endpoint needs it; `/health` is open.
- **Allowed accounts:** the API serves only the accounts listed in `Auth:AllowedAccountIds` (the token's `oid`). With none listed, nobody gets in. Anyone else gets 403 with their own account ID, so that the owner can add it. This holds even if the tenant lets others sign up.
- **Current user:** after the check, the API finds the `User` by `oid` (never the e-mail address) and creates it with a "Sugar bags" collection on the first sign-in; the query filters (§6) then limit all data to that user.
- **Development switch:** `Auth:UseDevelopmentUser` (API and web app) skips sign-in and uses one fixed local user. It is off by default and refused outside development. The development commands (`seed`, `import`, `reindex`) always work on that local user.

---

## 4. Container / Component View

### 4.1 Client: one Angular UI for all platforms

**Decision (ADR-13, v0.34):** an **Angular 22** single-page app in `src/client/` (standalone components, signals, zoneless), replacing the Blazor WebAssembly app built in plan steps 15–17 and 21. The screens and behaviour stay the same; the steps are in `05-angular-migration-plan.md`.

- **Web + Android:** the Angular app, installable as a **PWA** (Angular service worker). This is the Android client: the user installs it to the home screen. Camera capture works in mobile browsers (`<input type="file" accept="image/*" capture="environment">`).
- **Native Android / iOS (later):** **Capacitor** wraps the same Angular app, adding native camera and file access through plugins.
- Keep platform-specific code (camera, file picking) behind small services such as `CameraService`, with a browser implementation now and a Capacitor implementation later.
- The client talks to the API over HTTP only and keeps its own copies of the API's data shapes.

*The notes below describe the Angular app (NG2–NG8). The Blazor projects `SugarBags.UI` and `SugarBags.Web` stay in the repository, unused, until NG10.*

**As built (plan step 15, Angular since NG2):**
- `src/client/src/app/` holds the routes (`app.routes.ts`), the shell (`app.ts`), pages, the typed `ApiClient` (`api/`, its own copies of the API's data shapes) and `CameraService` (`camera/`: a file input with `capture="environment"`, opened directly in the tap handler because browsers open a picker only straight after a tap). It talks to the API over HTTP only.
- The web app finds the API through **`apiBaseUrl`** in `src/environments/` (chosen at build time: `environment.ts` for the published app, `environment.development.ts` for `npm start`, `environment.dev-user.ts` for `npm run start:dev-user`). The API accepts browser calls only from the origins in **`Cors:AllowedOrigins`** (a list; in Azure the environment variable `Cors__AllowedOrigins__0`).
- Layout is mobile first: app bar on top and the two main destinations ("Collection", "Add item") in a bar at the bottom, within reach of the thumb (NFR-06); from 768 px wide they move into the app bar. Styles are Bootstrap 5.3.3 plus `styles.css` and component styles; the screens are pixel-identical to the Blazor app's.
- `public/staticwebapp.config.json` rewrites unknown paths to `index.html`, so that links into the app work on Azure Static Web Apps, and keeps `index.html` and the service-worker files from being cached by the browser.
- **Service worker:** Angular's `ngsw-worker.js` (`ngsw-config.json`) keeps the app's own files only, never API answers or photos; it is registered only when the app starts. `public/service-worker.js` is a clean-up worker that replaces the Blazor app's worker in installed apps: it deletes the `offline-cache-*` caches, removes itself and reloads the page (until a few months after NG10).

**Landing page:**
- Guests at `/` see a landing page (what the app does, how it works, what sucrology is, FAQ, **Sign in**). It is **plain HTML in `src/client/src/index.html`**, not an Angular page: the app has no server rendering, so this is the only way search engines read it, and it shows at once. A native app has no use for it. Its styles are in `css/landing.css`, scoped to `#landing`; the heading font (Bricolage Grotesque, SIL OFL) is served from `fonts/`, not from Google.
- `js/boot.js` runs before the page is drawn. At `/`, with no `sugarbags.signedIn` in `localStorage`, it shows the landing page (class `guest`); otherwise it hides it (class `app`). `main.ts` starts the app only with the class `app` and loads it as a separate chunk, so guests download a ~100-byte script besides `boot.js` and no service worker is registered for them. Without scripts the landing page shows.
- The app's `SignInFlags` set `sugarbags.signedIn` whenever a user is signed in; **Sign out** removes it, and after signing out the page is loaded again so that the landing page shows. A user whose sign-in has expired still has the hint, so they get the app and its automatic sign-in (§3.1).
- **Sign in** on the landing page opens `/sign-in`, which starts the app and signs in, then opens the collection (straight away when already signed in).
- For search engines: one `h1`, a section per topic, title and description, `canonical` and Open Graph tags for `https://sucrology.app/`, JSON-LD (`WebSite`, `WebApplication`, `FAQPage`, kept in step with the visible FAQ), `robots.txt` and `sitemap.xml`.
- **Languages:** the landing texts carry `data-i18n` keys (`data-i18n-html` for text with markup, `data-i18n-aria`, `data-i18n-content` for meta tags). `boot.js` chooses the language (same rule as the app, below) and sets `<html lang>`; for Polish it hides the page (class `i18n-pending`) and loads `js/landing-pl.js`, which replaces the texts and shows it (after at most 3 s, or if the file fails, the English page shows). English guests load nothing more. The `EN` / `PL` buttons in the header save the choice and reload. The JSON-LD and the PWA manifest stay in English.

**Collection browsing (plan step 16):**
- The list loads 60 items per page as the user scrolls (`IntersectionObserver`), and the browser skips laying out tiles far off screen (`content-visibility`), so long lists stay smooth (FR-12). Thumbnails load lazily.
- The name filter asks the API once typing pauses (300 ms); accents and case are ignored by the API (FR-11).
- `CollectionBrowseState` keeps filter, sort, loaded items and stats for the browser tab, so "back" from an item returns to the same tile. It is reused for 10 minutes only, because photo links expire after 15 (§7). The position is remembered as "which tile is at the top", not in pixels, because off-screen tiles have only estimated heights.
- The item page shows the cropped photo when there is one (otherwise the original); tapping opens the **original** full screen with zoom: pinch or wheel, drag, double-tap (FR-14). Scroll restoring (`collection/scroll-position.ts`) and zoom (`shared/zoom.ts`) are plain TypeScript, so a native app's web view uses them too.
- Deleting asks for confirmation. Editing checks the API's limits in the form and shows the API's own field errors.

**Adding an item and the duplicate check (plan step 17):**
- `PhotoCapture` (used by "Add item" and by "Add photo" on an item) shows the front-side hint, takes or picks the photo, and sends a **1024-pixel copy** made in the browser to `detect-corners`: corners are shares of the photo, so the small copy gives the same answer much faster than the original. The four corners can be dragged (`CornerEditor`, with a magnifier above the finger); a crossed shape is put in order when let go.
- The browser flattens the bag inside the corners the same way as the server (`camera/photo-tools.ts`: perspective warp, long side horizontal, turned clockwise), for the comparison view; the previews show the cut-out as the bag stood in the photo.
- The check sends the **original photo with the corners**, so the server skips its own corner detection (about 0.7 s per check locally instead of 1–2.5 s). Corners found on the small copy can differ slightly from the server's own; on four test bags the correct bag got the same level either way, a look-alike sometimes one level different.
- Both decision buttons record the decision at once (FR-30), so a "new" decision is kept even if the details are never saved. Saving after a check sends only `checkId`; saving without a check sends the photo and corners. The comparison shows cut-outs on both sides with linked zoom (`linkZoom`); a candidate without a photo shows its placeholder and details.
- Creating an item from a check cannot set the photo's side yet (the API takes `side` only with an uploaded photo); the side can be set when adding further photos.
- **Several photos:** the check uses only the first photo. Further photos are added on the details step (each cropped the same way) and uploaded one by one with `POST /api/items/{id}/photos` after the item is saved; they have no side. If one fails, the item stays saved and the page offers to try the remaining photos again, so the item is not created twice.

**Languages (ADR-14, `06-polish-language-plan.md`):**
- The interface is in English and Polish, translated at run time with **Transloco**: one build, one service worker, and switching needs no reload. Texts live in `src/app/i18n/en.json` and `pl.json` (keys grouped by screen; plurals as groups of forms chosen with `Intl.PluralRules`), each a chunk of the build loaded when first needed; no interface text is written directly in templates or code. Templates use the `t` pipe; errors and validation messages are kept as `Message`s (a key with values, or the API's own text) and translated when shown, so they follow a change of language.
- `I18n.start()` loads the language before the first page is drawn; the switcher (`EN` / `PL`) is in the app bar. Route titles are keys, which `TranslatedTitle` (a `TitleStrategy`) translates again when the language changes.
- The language is the saved choice (`localStorage` key `language`), else the first `pl` or `en` entry of the browser's `navigator.languages`, else English. `js/boot.js` (landing page) and the app's `I18n` service use the same rule; changing it sets `<html lang>`.
- Numbers, dates and country names (`Intl.DisplayNames`) follow the chosen language. The user's own data is not translated.
- The API stays language-neutral: its error messages carry stable codes, which the client translates, falling back to the API's English text (§7).

*Alternatives considered:* Blazor WebAssembly with MAUI Blazor Hybrid (ADR-05, used for the MVP; one C# codebase, but replaced by ADR-13). React/Next.js + React Native — larger ecosystem, but two UI codebases.

### 4.2 Backend: modular monolith

```mermaid
flowchart TB
    subgraph Clients
        WEB[Angular PWA<br/>web + Android]
        MAUI[Capacitor wrapper of the same app<br/>native Android / iOS, later]
    end

    subgraph Backend["ASP.NET Core API — Azure Container Apps"]
        direction TB
        EP[Minimal API endpoints]
        subgraph Modules
            CAT[Catalog module<br/>items, photos, filter]
            DUP[DuplicateDetection module<br/>pipeline orchestration]
            IMG[ImageProcessing module<br/>crop, normalize, thumbnails]
        end
        subgraph ML["ML adapters (interfaces)"]
            EMB[IImageEmbedder<br/>DINOv2 ONNX]
            GEO[IGeometricVerifier<br/>OpenCvSharp SIFT]
            TXT[ITextExtractor<br/>OCR]
        end
        BG[Background worker<br/>indexing jobs]
    end

    subgraph Data["Data services"]
        PG[(PostgreSQL + pgvector + pg_trgm<br/>Neon Free in MVP,<br/>Azure PostgreSQL as fallback)]
        BLOB[(Blob Storage<br/>originals, normalized, thumbs,<br/>keypoint files)]
        Q[[Storage Queue]]
    end

    WEB --> EP
    MAUI --> EP
    EP --> CAT
    EP --> DUP
    DUP --> IMG
    DUP --> EMB
    DUP --> GEO
    DUP --> TXT
    CAT --> PG
    CAT --> BLOB
    DUP --> PG
    CAT --> Q
    Q --> BG
    BG --> EMB
    BG --> GEO
    BG --> PG
    BG --> BLOB
```

**Why a modular monolith:** a single deployable is cheapest and simplest to run. Modules have clear boundaries, so the ML part can later be split into its own service (e.g. a Python/GPU container) without touching the rest — only the `IImageEmbedder` implementation changes to an HTTP client.

### 4.3 Suggested solution structure

```
SugarBags.sln
├─ src/
│  ├─ SugarBags.Api/                 ASP.NET Core host, endpoints, auth
│  ├─ SugarBags.Application/         use cases, interfaces (IImageEmbedder …)
│  ├─ SugarBags.Domain/              entities, value objects
│  ├─ SugarBags.Countries/           list of countries (code, names); no dependencies, used by Application and UI
│  ├─ SugarBags.Infrastructure/      EF Core, Blob, Queue, OCR clients
│  ├─ SugarBags.Vision/              ONNX embedder, OpenCV crop & SIFT verifier
│  ├─ SugarBags.Worker/              background indexing (can run in-process at first)
│  ├─ client/                        Angular PWA (ADR-13); a Capacitor wrapper later
│  ├─ SugarBags.UI/                  Blazor components (removed in migration step NG10)
│  └─ SugarBags.Web/                 Blazor WASM PWA host (removed in migration step NG10)
├─ tools/
│  └─ SugarBags.Eval/                console app: Recall@K evaluation on test set
├─ models/                           dinov2-small.onnx (via Git LFS or downloaded at build)
└─ docs/                             these documents
```

---

## 5. Key Sequences

### 5.1 "Check if I already have it"

```mermaid
sequenceDiagram
    actor U as User
    participant C as Client (Blazor)
    participant A as API / DuplicateDetection
    participant V as Vision (ONNX + OpenCV)
    participant DB as PostgreSQL
    participant B as Blob Storage

    U->>C: Take photo + adjust corners, and/or enter name
    C->>A: POST /api/duplicate-checks (image?, corners?, name?)
    alt Query has a photo
        A->>B: Store query image (temp, 7-day lifecycle)
        A->>V: Normalize (warp, resize, CLAHE)
        A->>V: Embed (DINOv2)
        V-->>A: 384-dim vector
        par Visual retrieval (items with photos)
            A->>DB: ORDER BY embedding <=> query LIMIT 50
        and Text retrieval (all items)
            A->>DB: name % query (pg_trgm) LIMIT 20
        end
        DB-->>A: Candidate set
        A->>B: Load candidates' stored keypoints
        A->>V: SIFT + RANSAC vs candidates with photos
        V-->>A: Inlier counts
    else Name only
        A->>DB: name % query (pg_trgm) LIMIT 20
        DB-->>A: Name-only candidates
    end
    A->>A: Fuse scores, assign tiers (name-only capped at 'Similar')
    A->>DB: Save DuplicateCheck + candidates
    A-->>C: checkId + top 10 candidates
    C-->>U: Ranked list, side-by-side compare
    U->>C: "It's new" / "It's a duplicate"
    C->>A: POST /api/duplicate-checks/{id}/decision
    A->>DB: Save decision (for tuning)
```

### 5.2 Adding an item (indexing)

```mermaid
sequenceDiagram
    participant C as Client
    participant A as API
    participant B as Blob
    participant DB as PostgreSQL
    participant Q as Queue
    participant W as Worker

    C->>A: POST /api/items (name, details, photo? or checkId?)
    A->>DB: Insert Item
    opt Photo provided (now or later via POST /api/items/{id}/photos)
        A->>B: Store original + normalized
        A->>DB: Insert ItemPhoto (side optional, status = Pending)
        A->>Q: Enqueue IndexPhoto(photoId)
    end
    A-->>C: 201 Created
    Q->>W: IndexPhoto
    W->>W: Thumbnail, embeddings (0°/180°), SIFT keypoints, pHash
    W->>B: Store thumbnail + keypoints file
    W->>DB: Save vectors, status = Indexed
```

Indexing details:
- The **normalized image** is the flattened bag (corners set by the user, otherwise detected; the whole photo if none are found). The keypoint file, the embeddings (all rotations) and the pHash are made from it, and the comparison view shows it. The thumbnail (long side 300 px) shows the bag as it stood in the photo; when that differs from the normalized image, an upright copy is stored too (`UprightBlob`, same container) for the item page. The API stores only the original at upload.
- The worker handles one photo at a time. A failure is retried with doubling delays (10 s, 20 s, …); after 5 attempts the photo is `Failed` and the message goes to the queue `index-photo-poison`. Waiting for a retry does not hold up other photos.
- Re-indexing (`reindex` command of the API) queues every photo again; results are replaced in place, and embeddings of other model versions are kept.
- The worker looks at an empty queue every few seconds, without touching the database.
- **With scale-to-zero** the worker runs only while the container does: a photo still queued when the container stops waits until the next request starts it. If that is noticeable, add a scale rule on the queue length (§8).

An item without a photo is a plain database row: no blob, no queue message, and it takes part in duplicate checks through name matching only (§2.4). Adding a photo later follows exactly the same indexing path, and from then on the item is also found visually. Reusing the photo from a duplicate check (via `checkId`) avoids a second upload and a second processing pass.

---

### 5.3 Details of the duplicate check

- **Shortlist (SQL):** the 50 items closest by cosine distance over all photos and rotations of the current model version, plus the 20 most similar names (trigram operator `%`, similarity at least 0.3). Every candidate gets both values. This SQL bypasses the query filters, so it restricts itself to the user's undeleted items.
- **Verification:** the candidates' keypoint files are loaded several at a time and cached in memory (up to 256 MB); candidates are then matched in parallel. Indexing a photo again removes its file from the cache (one replica).
- **Records:** every check is stored with the up to 10 candidates shown. The query photo goes to `queries` (removed after 7 days by a storage rule, plan step 22). `POST /api/search/by-photo` stores nothing.
- **Decision:** "Duplicate" (optionally with the existing item) or "New"; it can be changed. Creating an item with `checkId` reuses the query photo and its corners, records "New", and works once per check.
- **Time**, measured locally with 10,104 items (104 real photos, the rest synthetic), 50 candidates verified, Release build, 16 logical processors: median 1.1 s, **P95 2.5 s**, maximum 3.2 s on the server. Finding the bag's corners is the largest part (P95 2.1 s). Verifying candidates one after the other gave P95 3.0 s. A server with fewer processors will be slower.

---

## 6. Data Model

```mermaid
erDiagram
    USER ||--o{ COLLECTION : owns
    COLLECTION ||--o{ ITEM : contains
    USER ||--o{ PERSON : knows
    PERSON |o--o{ ITEM : "gave"
    ITEM ||--o{ ITEM_PHOTO : has
    ITEM_PHOTO ||--o{ PHOTO_EMBEDDING : has
    COLLECTION ||--o{ DUPLICATE_CHECK : runs
    DUPLICATE_CHECK ||--o{ CHECK_CANDIDATE : returns
    ITEM ||--o{ CHECK_CANDIDATE : suggested_as

    USER {
        uuid Id PK
        string ExternalId
        string DisplayName
    }
    COLLECTION {
        uuid Id PK
        uuid OwnerId FK
        string Name
        string ItemType
    }
    PERSON {
        uuid Id PK
        uuid OwnerId FK
        string Name "unique per owner, ignoring case"
    }
    ITEM {
        uuid Id PK
        uuid CollectionId FK
        string Name
        string Description
        string CountryCode "nullable: ISO 3166-1 alpha-2, e.g. PL"
        string City
        string Tags
        int YearAcquired
        uuid FromPersonId FK "nullable"
        datetime CreatedAt
    }
    ITEM_PHOTO {
        uuid Id PK
        uuid ItemId FK
        string Side "nullable: Front, Back, Other"
        string OriginalBlob
        string NormalizedBlob
        string ThumbnailBlob
        string UprightBlob "nullable"
        string KeypointsBlob
        bigint PHash
        double_array Corners "nullable: set by the user"
        string IndexStatus
        datetime CreatedAt
    }
    PHOTO_EMBEDDING {
        uuid Id PK
        uuid PhotoId FK
        int RotationDeg
        string ModelVersion
        vector Embedding
    }
    DUPLICATE_CHECK {
        uuid Id PK
        uuid CollectionId FK
        string QueryBlob
        string QueryName
        double_array QueryCorners "nullable"
        string Decision
        uuid ResultItemId
        datetime CreatedAt
    }
    CHECK_CANDIDATE {
        uuid CheckId FK
        uuid ItemId FK
        int Rank
        float VisualScore
        int Inliers
        float TextScore
        float FinalScore
        string MatchMode "Visual or NameOnly"
    }
```

Design notes:
- **`ModelVersion` on embeddings** — when the model changes, re-index in the background and switch over without downtime.
- **`ItemType` on Collection** — keeps the door open for coasters, labels, etc.
- **Photos are optional:** an `ITEM` may have zero `ITEM_PHOTO` rows. Thumbnails in lists come from the first photo, or a placeholder (FR-07). A computed/indexed "has photo" flag (or `EXISTS` subquery) supports the "items without photo" filter (FR-16).
- **`Side` is nullable**; the matcher ignores it and compares against all photos. It is used only for display order (front first).
- **`PHash`** — cheap exact-duplicate guard (same file uploaded twice); would also help if bulk import is ever added.
- **`CHECK_CANDIDATE`** gets a `MatchMode` value (`Visual` / `NameOnly`) so name-only suggestions can be labelled and evaluated separately.
- **`PERSON`** is a name in a user's list for the "From" field (FR-08, FR-09); besides id and name it holds only the owner. The ownership filter hides other users' people. Names are unique per owner, ignoring upper and lower case (index on `(OwnerId, lower("Name"))`). Saving an item with a new name adds the person. An item's person cannot be removed from under it (restrict).
- **`Corners`** keeps the four corners a user set (as shares of the upright photo), so that a photo can be indexed again with them. `CreatedAt` orders an item's photos.
- **Query filters:** every query sees only the current user's data. Background work without a user switches the filter off explicitly. Writes are not filtered, so the code that writes checks ownership.
- **Deleting is permanent:** removing an item removes its photos, embeddings and places in earlier checks (database cascade) and then its files in storage. The check itself stays.
- Indexes: GIN trigram on `ITEM.Name` with `unaccent`, built on `lower(immutable_unaccent(column))` (a wrapper, because `unaccent()` cannot be used in an index); searches must use the same expression. An HNSW index on `PHOTO_EMBEDDING.Embedding` (cosine) is **optional and omitted in the MVP**: a plain scan over ~80k vectors takes milliseconds, and the index would consume scarce storage on the free database tier (§8.1). Add it only if the search gets slow or the database moves to Azure.

---

## 7. API Sketch

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/items?name=&hasPhoto=&country=&sort=&page=&pageSize=` | Browse & filter (FR-10..13, FR-16, FR-17); `country` is a code or `none` for items without one |
| GET | `/api/items/{id}` | Item detail |
| POST | `/api/items` | Create item (`countryCode` is a code from the list, or left out); photo optional, or reuse via `checkId` |
| PUT | `/api/items/{id}` | Update |
| DELETE | `/api/items/{id}` | Delete permanently, with its photos |
| POST | `/api/items/{id}/photos` | Add photo at any time (`side` optional) |
| DELETE | `/api/photos/{id}` | Remove photo |
| POST | `/api/images/detect-corners` | Suggest crop corners for the UI (form: `photo`; returns `found` and eight shares) |
| POST | `/api/duplicate-checks` | Run the check → `checkId` and candidates; form: `photo` and/or `name`, optional `corners` |
| POST | `/api/duplicate-checks/{id}/decision` | Record decision: JSON `decision` ("Duplicate" or "New"), optional `itemId` |
| POST | `/api/search/by-photo` | Search without adding (FR-15) |
| GET | `/api/people` | The people of the "From" field, with the number of items of each (FR-09) |
| PUT | `/api/people/{id}` | Rename: JSON `name`; 409 when another person has it |
| DELETE | `/api/people/{id}` | Remove; 409 while items are connected |
| GET | `/api/countries` | The countries of the user's items with the number of items each, in list order; items without a country last, as `code: null` (FR-17) |
| GET | `/api/stats` | Item count, share of items with photos, database size (to watch the Neon Free 0.5 GB limit) |
| GET | `/health` | Says that the process answers; does not touch the database, so that probes don't keep Neon awake |

Conventions of the catalog endpoints:
- `sort` is `newest` (default), `oldest` or `name`; `pageSize` is at most 100 (default 30). Metadata filters (FR-13) are not implemented yet.
- Creating an item and adding a photo take a **form** (`multipart/form-data`), so that a photo can come along: the item's fields (`from` is the person's name), `photo`, `side`, `corners` (eight shares 0..1, comma-separated). `PUT` takes JSON and replaces all of the user's fields.
- Photos are JPEG, PNG or WebP (checked by content) up to 20 MB. HEIC is not accepted.
- Errors are `ProblemDetails`; validation errors list the fields. Messages meant for the user are English and also carry **stable codes** for the client's translations (FR-60): validation problems have `codes` next to `errors` (per field, `{ code, values }` for each message, in the same order), other problems `code` and `values` next to `detail`. The codes and English texts are defined in one place, `UserMessage` (Application); the client's key is `errors.<code>`, and it shows the English text for a code it does not know. Codes: `tooLong` (`max`), `characterNotAllowed`, `unknownCountry`, `yearOutOfRange` (`min`, `max`), `nameRequired`, `photoTooLarge` (`mb`), `photoType`, `photoRequired`, `photoUnreadable`, `photoOrCornersUnusable`, `sideInvalid`, `cornersInvalid`, `photoOrCheck`, `photoOrName`, `noSuchItem`, `noSuchCheck`, `checkAlreadyUsed`, `checkPhotoGone`, `sortInvalid`, `pageInvalid`, `pageSizeInvalid` (`max`), `countryFilterInvalid` (`none`), `decisionInvalid`, `personNameTaken`, `personInUse`. Errors written by ASP.NET Core itself (unreadable JSON, wrong parameter types) have no code. Another user's item or photo is answered like a missing one (404).
- In development the API describes itself at `/openapi/v1.json`, browsable at `/swagger`.

Not in the MVP: `/api/export` and bulk import endpoints (FR-40..42, *Could*).

Photos are served through short-lived **SAS URLs** (NFR-10), with thumbnails cached by the client.

---

## 8. Deployment (Azure, with a hosted database)

```mermaid
flowchart LR
    DEV[GitHub repo] -->|GitHub Actions| GHCR[GitHub Container Registry<br/>ghcr.io, public image]
    DEV -->|GitHub Actions| SWA[Azure Static Web Apps<br/>Blazor WASM PWA]
    GHCR --> ACA[Azure Container Apps<br/>API + worker<br/>0..1 replicas]
    JOB[Container Apps Job<br/>nightly pg_dump<br/>standard PostgreSQL image]
    SWA -->|HTTPS /api| ACA
    ACA -->|TLS| PG[(PostgreSQL<br/>Neon Free - MVP<br/>Azure PostgreSQL B1ms - fallback)]
    ACA --> ST[(Storage Account<br/>Blob + Queue)]
    JOB --> PG
    JOB --> ST
    ACA --> AI[Application Insights]
    ENTRA[Entra External ID] -.tokens.-> SWA
    ENTRA -.validation.-> ACA
```

| Component | Service | Why |
|---|---|---|
| Frontend | **Azure Static Web Apps** (Free tier) | Free hosting for the static Blazor WASM app, custom domain, HTTPS |
| API + worker | **Azure Container Apps** (consumption) | Scale-to-zero keeps idle cost near zero; enough CPU/RAM for ONNX + OpenCV; container image bundles native OpenCV libs cleanly |
| Container registry | **GitHub Container Registry** (ghcr.io) (MVP); **Azure Container Registry Basic** (paid fallback) | Free for public images; built into the GitHub Actions workflow already in use. Azure Container Registry costs ~5 USD/month. See §8.2 |
| Database | **Neon Free** (MVP); **Azure Database for PostgreSQL – Flexible Server** (paid fallback) | Same PostgreSQL engine, so no code differs between them. Provides `pgvector` and `pg_trgm`; one database for relational data, vectors and fuzzy text. Neon Free costs nothing; see §8.1 |
| Database backup | **Azure Container Apps Job** (scheduled) | Nightly `pg_dump` to an Azure Files share, because Neon Free keeps only 6 hours of restore history. Covers NFR-09 for the database |
| Files | **Blob Storage** (Hot for thumbnails, Cool for originals) | Cheap; lifecycle rule deletes temporary query images |
| Auth | **Microsoft Entra External ID** | Successor to Azure AD B2C (B2C is no longer offered to new customers) |
| Secrets / monitoring | Container Apps secrets, Log Analytics, Application Insights | No extra secret service for two values (§8.3) |

**Rough monthly cost (hobby scale; main prices checked in October 2026 — confirm with the Azure Pricing Calculator):**

| Scenario | Estimate | Breakdown |
|---|---|---|
| **MVP with Neon Free** | **~1–3 USD/month** | Blob Storage well under 1 USD; Log Analytics and Application Insights ~0–2 USD (est.); the backup file share well under 1 USD; container registry 0 USD (ghcr.io, public image); Container Apps within its monthly free grant at single-user traffic; Static Web Apps Free; Entra External ID free (first 50,000 monthly active users); database 0 USD. |
| **Fallback with Azure PostgreSQL B1ms** | **~18–22 USD/month** | The above plus ~17–19 USD for the database (compute ~13–15 USD depending on region, plus ~4 USD for provisioned storage, est.). Burstable servers have no reserved-pricing discount. |

Cold start after scale-to-zero adds a few seconds to the first request — set min replicas = 1 (adds an idle charge, roughly 5–15 USD, est.) if that becomes annoying. Using Azure Container Registry Basic instead of ghcr.io would add ~5 USD/month (about 0.167 USD/day). Versions before 0.4 of this document left the container registry out of the estimate altogether.

### 8.1 Database hosting: Neon Free for the MVP, Azure PostgreSQL as fallback

The design needs real PostgreSQL (`pgvector`, `pg_trgm`, `unaccent`), but not Azure's. A managed instance on Azure costs ~17–19 USD/month, most of the whole bill. A hosted PostgreSQL with a free tier covers a single-user collection at no cost, and because the code only uses standard PostgreSQL features, moving between the two is a data copy, not a rewrite (ADR-09).

| | **MVP: Neon Free** | **Fallback: Azure Database for PostgreSQL B1ms** |
|---|---|---|
| Cost | 0 USD | ~17–19 USD/month |
| Limits | 0.5 GB storage and 100 compute-hours per month per project. Compute suspends after 5 minutes idle (not configurable on Free) | Pays for provisioned disk (about 32 GiB minimum, est.); no limit relevant at this scale |
| Restore history | 6 hours | Automated backups, 7–35 days retention |
| Extensions | `pgvector` available. **`pg_trgm` and `unaccent` must be verified before building** | `pgvector`, `pg_trgm`, `unaccent` after allow-listing them (server parameter `azure.extensions`) |
| Network | Public endpoint over TLS, cross-cloud; choose an EU region close to the Azure region | Same region as the API; private networking possible |
| First query after idle | Wake-up delay | Always on |

**Rules for the MVP**
- **Storage budget.** ~120 MB of vectors at 10,000 items (§2.2) plus item data fits within 0.5 GB **only without the HNSW index**. `/api/stats` reports the database size; treat ~0.4 GB as the signal to act.
- **Connections.** Use Neon's pooled connection string and enable EF Core's retry-on-failure policy, so the first request after an idle period (database waking up) does not fail.
- **Backups.** A scheduled Container Apps Job runs `pg_dump` nightly and writes the file to an Azure Files share in the same storage account, keeping 30 days of dumps (§8.3). **Test a restore once** into a scratch database before relying on it.
- **Extensions check.** The first task in build step 2 is to enable `vector`, `pg_trgm` and `unaccent` on a Neon project. If one is missing, go straight to the fallback.

**When to switch to Azure PostgreSQL**
- the database approaches ~0.4 GB,
- Neon's free terms change or a limit is hit (for example the compute-hour quota),
- wake-up delay or cross-cloud latency becomes annoying,
- the app grows into a multi-user product.

**How to switch:** create the Azure server, allow-list and create the three extensions, `pg_dump` from Neon and `pg_restore` into Azure, change the connection string, then run `SugarBags.Eval` to confirm the results are unchanged. No code changes are expected. The same steps work in reverse.

**Considered and rejected:** Supabase Free (projects pause after a week of inactivity, which suits an irregularly used app badly); SQLite (the vector and name search would have to be reimplemented in C#, and Container Apps has no persistent local disk); Azure SQL Database free offer (a different engine, so the `pgvector` + `pg_trgm` design would be lost).

### 8.2 Container registry: GitHub Container Registry for the MVP

The backend image is built by GitHub Actions and pulled by Azure Container Apps. Azure Container Registry is not needed for that: Container Apps can pull from any registry, and ghcr.io sits next to the source code.

| | **MVP: GitHub Container Registry (ghcr.io)** | **Fallback: Azure Container Registry Basic** |
|---|---|---|
| Cost | 0 USD for public images. Private images share the account quota (GitHub Free: 500 MB storage, 1 GB data transfer per month) | ~5 USD/month |
| Limits | Public: none to watch. GitHub also states that container image storage and bandwidth is currently free and promises at least a month's notice before that changes | 10 GB included |
| Authentication from Container Apps | None for a public image. Private image: username + personal access token with `read:packages`, stored as a Container Apps secret | Managed identity, no stored credentials |
| Fit | Image tagged with the commit ID, pushed with the built-in `GITHUB_TOKEN` | Same workflow, different login step |

**Rules for the MVP**
- **Public image** (the repository is public — confirmed). The image will likely be a few hundred MB (.NET runtime, native OpenCV, DINOv2 model), which could exceed the private quota, and every pull from a cold start would count against the transfer allowance.
- **No secrets in the image.** Connection strings, keys and tokens come from Container Apps secrets at runtime. DINOv2 is Apache-2.0, so including its weights in a public image is allowed.
- **Image size.** If the image grows too large, download the model from Blob Storage at startup instead of baking it in, accepting a slightly longer cold start.
- **As built (plan step 24):** multi-stage `Dockerfile` on the .NET 10 Ubuntu images, linux-x64, running without root rights on port 8080; the model is downloaded and checksum-verified during the build. About 670 MB. OpenCV comes from the **headless** package `OpenCvSharp4.official.runtime.linux-x64.slim` (Apache-2.0): the full package needs the GTK desktop libraries. `.dockerignore` lets in only listed files. GitHub Actions tests every push, and on `main` builds the image, pushes it and updates the Container App, signing in to Azure with OpenID Connect.
- **Measured in the container** (limited to 2 processors, 4 GiB, on the development computer, 104 items): same matches as the Windows build on the 26 queries tried; about 950 MB of memory used; indexing about 1.9 s per photo; a check sent with corners median 2.1 s, slowest 3.1 s (server finding the corners: median 2.8 s, slowest 5.0 s). **Azure's processors are likely slower, so NFR-03 (3 s) must be measured on the deployed app.**
- **The backup job** (§8.1) uses a standard PostgreSQL image from a public registry and does not use this registry.

**When to switch to Azure Container Registry:** the repository or image must be private and exceeds the free quota; GitHub starts charging for the container registry; or you want managed-identity authentication. **How:** change the login step in the workflow and the registry address in Container Apps. No application code changes.

### 8.3 How the MVP is deployed

All resources are described in `infra/main.bicep`; the commands are in `infra/README.md`.

- **One replica at most** (0–1), because the API applies database migrations when it starts. A new release may overlap the old replica for a moment; EF Core's migration lock covers that.
- **Size:** 2 processors and 4 GiB, since a duplicate check uses all processors it gets (§5.3). Still within the free monthly grant when the app is used now and then (estimate: about 25 hours of running time a month).
- **No stored secrets except the database:** the API reaches Blob Storage and queues with its **managed identity** (roles *Storage Blob Data Contributor*, which includes signing read addresses, and *Storage Queue Data Contributor*). The two database strings are **Container Apps secrets**, typed in by the owner; there is no Key Vault.
- **Two database strings:** the API uses Neon's **pooled** address in the .NET format; `pg_dump` needs the **direct** address as a URL.
- **Backup:** the job `sugarbags-backup` runs `pg_dump --format=custom` every night at 02:00 UTC, writes to the **Azure Files share** `backups` (the standard PostgreSQL image cannot upload to Blob Storage, but can write to a mounted share), checks the file, and then deletes dumps older than 30 days. Mounting the share needs the storage account key, which only the Container Apps environment holds. **Photos are not in the backup** (see `ideas.md`).
- **Storage rules:** query photos are deleted after 7 days; originals move to the Cool tier after 30.
- **Probes:** HTTP `/health` once the real image runs; the placeholder image of the first deployment is only checked on its port.
- **Monitoring:** container logs go to Log Analytics (capped at 1 GB a day). The API sends requests, calls to other services (such as Blob Storage), logs, exceptions and metrics to **Application Insights** with Microsoft's OpenTelemetry package, only when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set (so not in local development). Nothing is sampled away; `/health` requests and the indexing worker's queue polls are left out. **Not covered:** database queries as calls of their own, the timing of single indexing or matching steps, and errors in the browser.
- **Regions:** everything in Germany West Central, near the database, except the Static Web App (East US 2: it is offered in few regions and West Europe took no new customers; its files are served worldwide).
- **Own domain:** the web app moves to `sucrology.app` (DNS at Cloudflare, without its proxy; steps in `04-domain-plan.md`). The template's `webDomain` adds it to the API's allowed origins (`Cors__AllowedOrigins__1`); the Azure address stays allowed. The domain is connected to the Static Web App by hand, and the API keeps its Azure address.
- **Web app:** the workflow `deploy-web.yml` runs the tests, builds the Angular app (`npm ci`, `npm run build`, production settings from `environment.ts`) and uploads `src/client/dist/client/browser` to the Static Web App with its deployment token. Until NG10 the Blazor app can be put back by reverting the commit "Step NG8" and pushing.
- **Local development** uses Docker (PostgreSQL with pgvector, Azurite); Neon is only used by the deployed app. Fixed local ports: web `https://localhost:7100`, API `https://localhost:7200`, as registered for sign-in.

---

## 9. Architecture Decision Records (summary)

| # | Decision | Rationale | Revisit when |
|---|---|---|---|
| ADR-01 | Hybrid retrieval: DINOv2 embeddings + SIFT/RANSAC verification + fuzzy text | Combines robustness (embeddings) with precision on near-identical designs (geometry) | Spike shows Recall@5 < 95% |
| ADR-02 | Self-hosted ONNX models in .NET, not a paid vision API | No per-call cost, no lock-in, works offline-capable later, stays in C# | Need GPU-class models |
| ADR-03 | Modular monolith on Container Apps | Lowest cost and complexity for one developer | Multiple teams / heavy ML load |
| ADR-04 | PostgreSQL + pgvector + pg_trgm (hosting: see ADR-09) | One store for relational, vector and fuzzy text search | >1M vectors |
| ADR-05 | *Superseded by ADR-13.* Blazor WASM PWA for MVP (web + Android); MAUI Blazor Hybrid for native Android (Phase 2) and iOS (Phase 3) | One C# UI codebase; PWA avoids app-store work in the MVP | PWA limitations (camera, offline) block usage |
| ADR-06 | Human-in-the-loop final decision; optimize for recall | Similar designs make fully automatic decisions unreliable | Never, for this domain |
| ADR-07 | Crop/perspective normalization before matching | Background & perspective are the dominant error sources | — |
| ADR-08 | Photos optional; per-pair matching mode with name-only fallback, capped at "Similar" | Many items will lack photos (no bulk import); a name alone cannot prove identical design | Bulk import is added or photo coverage is near 100% |
| ADR-09 | MVP database on **Neon Free**; Azure Database for PostgreSQL B1ms as the paid fallback; nightly `pg_dump` to an Azure Files share | Saves ~17–19 USD/month, most of the bill; identical engine and code; low lock-in (dump/restore); free tier fits the expected data size without an HNSW index | Database nears ~0.4 GB, Neon free terms change, latency/wake-up annoys, or multi-user product |
| ADR-10 | Container images in **GitHub Container Registry** (public image); Azure Container Registry Basic as fallback | Saves ~5 USD/month; the image is built in GitHub Actions anyway; Container Apps can pull from any registry | Repository/image must be private and exceeds the free quota, GitHub changes pricing, or managed-identity auth is wanted |
| ADR-11 | Database strings as **Container Apps secrets**, storage through a **managed identity**; no Key Vault | One service less to pay for and look after; only two secrets | More secrets, several apps sharing them, or rotation rules |
| ADR-12 | **At most one API replica**, which applies migrations at startup | Simplest safe option for one user | More users (checks share the processors): then migrate in a separate deployment step |
| ADR-13 | **Angular 22 SPA** (TypeScript) for the web app instead of Blazor WebAssembly, with the same screens; native apps later by wrapping it with **Capacitor** | Owner's choice of front-end technology; larger ecosystem and tooling for the web client; one UI codebase is kept through Capacitor; the API is unchanged | Capacitor cannot give what a native app needs, or the client grows beyond what one SPA can hold |
| ADR-14 | **Runtime translation with Transloco** (English, Polish) instead of Angular's compile-time i18n; the API sends error codes, not translated text | One build, one deployment and one service worker; the language switches without a reload; the API stays language-neutral | Many languages, or startup time suffers from loading translations |

---

## 10. Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Embeddings confuse same-brand variants | Wrong "very likely" | Geometric verification; side-by-side compare; tune on tricky pairs |
| Glossy/crumpled bags defeat SIFT | Lower re-rank quality | Fall back to visual score; later SuperPoint+LightGlue |
| Auto-crop fails on odd shapes (sticks, torn bags) | Poor matching | Manual corner adjustment; allow "no crop" |
| Many existing items have no photo (no bulk import) | Real duplicates missed by the visual matcher | Name-only matching (§2.4); "items without photo" filter; photo-coverage indicator; FR-28 lets a duplicate check add the first photo to an existing item |
| Name-only matches are noisy (same café, many designs) | Many "Similar" suggestions | Cap at "Similar", clear "name only" label, threshold tuned on logged decisions |
| ONNX/OpenCV native deps on Linux containers | Deployment friction | Use `OpenCvSharp4.official.runtime.linux-x64.slim` and a tested Dockerfile early |
| Model/algorithm changes break accuracy silently | Regressions | `SugarBags.Eval` tool + test set run in CI |
| Neon Free 0.5 GB cap is reached | Writes fail or forced upgrade | No HNSW index; database size shown in `/api/stats`; switch to Azure PostgreSQL (§8.1) |
| Neon Free keeps only 6 hours of restore history | A bad deletion or migration could not be undone later | Nightly `pg_dump` to an Azure Files share; test one restore |
| Database wakes from idle on the first request | Slow or failed first call | Pooled connection string; EF Core retry policy; the UI shows a loading state |
| Free-tier terms change or a required extension is unavailable | Forced move or blocked design | Verify `pg_trgm`/`unaccent` early; documented switch path to Azure PostgreSQL (§8.1) |
| Database hosted by a second vendor, cross-cloud | Extra latency; one more account to secure | Choose a nearby EU region; TLS only; store the connection string as a secret |
| Container image is large (OpenCV + model) | Private image could exceed ghcr.io free quota; slower cold start | Public image; or download the model at startup; or switch to Azure Container Registry (§8.2) |
| Secrets accidentally baked into a public image | Credential leak | Secrets only via Container Apps secrets; no `.env` files in the build context; scan the image in CI |
| GitHub changes free terms for the container registry | Small monthly cost appears | Advance notice promised; documented switch to Azure Container Registry (§8.2) |

---

## 11. Recommended Build Order (for Claude Code)

1. **Algorithm spike first** (`tools/SugarBags.Eval`): photograph ~100 bags twice, implement crop → DINOv2 → top-K, measure Recall@1/@5. Then add SIFT re-ranking and measure again. *Do not build UI until this works.*
2. Domain + EF Core + PostgreSQL on **Neon Free** (first verify that `vector`, `pg_trgm` and `unaccent` can be enabled) + Blob storage; item CRUD and name filter.
3. Duplicate check endpoint using the spike code, including the name-only mode (§2.4); background indexing worker.
4. Blazor PWA: grid with placeholders, name filter and "without photo" filter, add-item flow (photo optional, with the "front side first" hint) and crop tool, candidate list, side-by-side compare. Verify it installs and the camera works on Android.
5. Auth (Entra External ID), deployment pipeline (GitHub Actions builds and pushes the image to ghcr.io, then deploys to Container Apps), and the nightly `pg_dump` backup job (test a restore once).
6. Phase 1.1: decision logging, threshold tuning.
7. Phase 2: native Android app (Capacitor around the Angular app, ADR-13), browsing by country (FR-17; done in the PWA in v0.33).
8. Phase 3: iOS app; re-evaluate import/export.

**Tip:** put both documents in `/docs` and add a `CLAUDE.md` at the repo root that points to them, states the conventions (C#, .NET 10, Minimal APIs, EF Core, modular monolith), and says "the duplicate detection pipeline is specified in docs/02-architecture.md §2". Claude Code reads `CLAUDE.md` automatically at the start of each session.
