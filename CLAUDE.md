# CLAUDE.md

## Project

Sugar Bag Collection Organizer — a personal collection cataloguing app with a "check if I already have it" duplicate-detection feature based on photo matching (DINOv2 embeddings + SIFT geometric verification + fuzzy text), built as an Angular web app / PWA over an ASP.NET Core Minimal API (it replaced a Blazor WASM app, `docs/05-angular-migration-plan.md`), deployed to Azure Container Apps + Static Web Apps with a Neon PostgreSQL (pgvector) database.

The documents in `docs/` are the source of truth:
- `docs/01-requirements.md` — functional/non-functional requirements
- `docs/02-architecture.md` — architecture, algorithm design, data model, deployment, ADRs
- `docs/03-mvp-plan.md` — the step-by-step implementation plan (this is the plan you are executing)
- `docs/04-domain-plan.md` — the plan for the `sucrology.app` domain (done)
- `docs/05-angular-migration-plan.md` — the plan for replacing the Blazor web app with Angular (steps NG1–NG10; the same rules apply, commits are named `Step NGn: <title>`)
- `docs/06-polish-language-plan.md` — the plan for the Polish language version (steps L1–L7; the same rules apply, commits are named `Step Ln: <title>`)
- `docs/ideas.md` — the user's list of ideas for the future; keep it a short checklist (one line per idea, `- [ ]` open, `- [x]` done)

## Communication

- Answer shortly and concisely. No preamble, no recap of what was just done beyond what the user needs.

## Conventions

- C# / .NET 10, ASP.NET Core **Minimal APIs**.
- **PostgreSQL 18** (Neon, Frankfurt region). Local development uses the same major version.
- EF Core with **Npgsql** + **pgvector** (`Pgvector.EntityFrameworkCore`) for the `vector(384)` column. No HNSW index (architecture §8.1) — brute-force cosine search via SQL.
- **Modular monolith**: `Domain ← Application ← Infrastructure/Vision/Worker ← Api`. Don't add new cross-layer references that invert this.
- **Web client** (`src/client/`): Angular 22, TypeScript strict mode, standalone components, signals, zoneless, built-in control flow; `npm` with a committed `package-lock.json`. It talks to the API over HTTP only. **No visual changes** compared with the Blazor app during the migration. Until step NG10 the Blazor projects (`SugarBags.UI ← SugarBags.Web`) still exist.
- **Languages:** English and Polish (Transloco). No interface text is written directly in templates or code: every text has a key in both `src/client/src/app/i18n/en.json` and `pl.json` (templates: the `t` pipe).
- npm packages need the same licence check as NuGet packages (NFR-12).
- ML/vision behind interfaces: `IImageEmbedder`, `IGeometricVerifier`. Implementations live in `SugarBags.Vision` / `SugarBags.Infrastructure`.
- **OpenCvSharp4** for image work (not Emgu CV). Prefer OpenCvSharp over ImageSharp.
- All libraries and models used must allow **commercial use** (NFR-12) — check the license before adding a dependency.
- Central package management: add new package versions to `Directory.Packages.props`, reference without a version in individual `.csproj` files.

## Rules for every CLAUDE CODE step in `docs/03-mvp-plan.md`

1. Read the step, the document sections it lists under **Docs**, and this file before starting.
2. Only do what the step describes. If something in the documents is wrong or missing, fix the document and add a change-log entry instead of silently deviating.
3. Finish by checking every **Done when** item, ticking the step in the plan's status table, and making **one local commit** named `Step N: <title>`.
4. **Never** ask for secrets (passwords, connection strings, client secrets) in the chat and never commit them. Secrets go into .NET user-secrets locally, Container Apps secrets in Azure, and GitHub Actions secrets in CI — the user types them in themselves.
5. Claude Code commits locally; the user pushes (`git push`) when they are happy with the step, or explicitly asks Claude Code to push.

## Common commands

```bash
# Fetch the DINOv2 ONNX model into models/ (checksum-verified; tools/get-model.ps1 on Windows)
tools/get-model.sh

# Build everything
dotnet build

# Run all tests
dotnet test

# Start local PostgreSQL + Azurite (stop: docker compose down; -v also deletes the data)
docker compose up -d --wait

# SQL prompt on the local database
docker compose exec postgres psql -U sugarbags -d sugarbags

# EF Core migrations (once per clone: dotnet tool restore)
dotnet ef migrations add <Name> --project src/SugarBags.Infrastructure --startup-project src/SugarBags.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/SugarBags.Infrastructure --startup-project src/SugarBags.Api

# Run the API (https://localhost:7200)
dotnet run --project src/SugarBags.Api --launch-profile https

# Add 10,000 synthetic items (development only; API docs while running: /swagger)
dotnet run --project src/SugarBags.Api --launch-profile https -- seed

# Import photos as items to check against (path is relative to the API's folder)
dotnet run --project src/SugarBags.Api --launch-profile https -- import ../../testdata/gallery

# Queue all photos for indexing again (the running API does the work)
dotnet run --project src/SugarBags.Api --launch-profile https -- reindex

# Run the web app (https://localhost:7100; in src/client, after npm install)
npm start
# ... without sign-in (the API needs Auth:UseDevelopmentUser=true)
npm run start:dev-user

# Web app checks (in src/client): unit tests, lint, production build, screen tests (API running, dev-user mode)
npm test
npm run lint
npm run build
npm run e2e

# Run the evaluation tool (once testdata/ exists — see step 3)
dotnet run --project tools/SugarBags.Eval -- --data testdata
```

Local services are described in `README.md` ("Run locally"). `dotnet test` needs Docker (Testcontainers).
