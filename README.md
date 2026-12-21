# Collection-Organizer

Sugar Bag Collection Organizer — catalogue a sugar-bag collection with photos and check whether a bag is already in the collection before adding it, using photo-based duplicate detection.

See [`docs/01-requirements.md`](docs/01-requirements.md), [`docs/02-architecture.md`](docs/02-architecture.md) and [`docs/03-mvp-plan.md`](docs/03-mvp-plan.md) for requirements, architecture and the implementation plan, [`docs/04-domain-plan.md`](docs/04-domain-plan.md) for moving the app to `sucrology.app`, and [`docs/ideas.md`](docs/ideas.md) for ideas for the future.

## How to build

```bash
dotnet build
dotnet test
```

Requires the .NET 10 SDK. Some tests start their own database and storage emulator, so Docker Desktop must be running.

## Run locally

Requires Docker Desktop (running), Node.js 22.22, 24.15 or 26, and the embedding model (`tools/get-model.ps1` or `tools/get-model.sh`, once). Local development uses its own database and storage emulator; it never touches the deployed data.

```bash
# 1. Start PostgreSQL (with pgvector) and Azurite (Azure Storage emulator)
docker compose up -d --wait

# 2. Once per computer: trust the local HTTPS certificate
dotnet dev-certs https --trust

# 3. Run the API (https://localhost:7200) and, in a second terminal, the web app (https://localhost:7100)
dotnet run --project src/SugarBags.Api --launch-profile https
cd src/client && npm install && npm start
```

At startup the API applies pending database migrations and creates missing storage containers and queues.

| Service | Address | Credentials (local dummies) |
|---|---|---|
| PostgreSQL 18 | `127.0.0.1:5432`, database `sugarbags` | `sugarbags` / `sugarbags_local` |
| Azurite blobs / queues | `127.0.0.1:10000` / `10001` | `UseDevelopmentStorage=true` |

The API reads these from `src/SugarBags.Api/appsettings.Development.json`.

## Sign-in

You sign in with Google (through the Entra external tenant), and the API serves **only the accounts you list**.

1. Start both apps, open <https://localhost:7100> and sign in.
2. The first time, the page says the account is not allowed and shows its **account ID**.
3. Add the ID to the API's list (kept in .NET user-secrets, outside the repository), then restart the API:
   ```bash
   dotnet user-secrets set "Auth:AllowedAccountIds:0" "<account ID>" --project src/SugarBags.Api
   ```

Your user and an empty collection are created on the first allowed sign-in.

The browser stays signed in, and the app signs you in by itself when it can. After **Sign out** it waits until you press **Sign in**. On a shared device, also sign out of Google.

**To work without sign-in** (development only), set `Auth:UseDevelopmentUser` to `true` in `src/SugarBags.Api/appsettings.Development.json` (or the environment variable `Auth__UseDevelopmentUser=true`) and start the web app with `npm run start:dev-user`. Everything then runs as one fixed local user. The commands `seed` and `import` always add to that user's collection, so you see their items only this way.

## The web app

The web app is an Angular app in `src/client/` (it replaced the Blazor app, [`docs/05-angular-migration-plan.md`](docs/05-angular-migration-plan.md)). Open <https://localhost:7100>. The home page shows how many bags the collection holds, read from the API, so the API must be running too. The app finds the API through `apiBaseUrl` in `src/client/src/environments/`; the API accepts calls only from the origins listed in its `Cors:AllowedOrigins`.

To have something to browse, add made-up items (`-- seed`) and import photos (`-- import`, see below). The app is a PWA: in Chrome or Edge, the install icon in the address bar (or the menu's "Install app") adds it like an installed program. To try it on a phone-sized screen, use the browser's device toolbar (F12, then Ctrl+Shift+M). During development there is no service worker, so changes show at once.

```bash
cd src/client
npm install                # once, and after package.json changes
npm start                  # https://localhost:7100, signing in (exports the .NET development certificate to .certs/ first)
npm run start:dev-user     # https://localhost:7100 without sign-in; the API needs Auth:UseDevelopmentUser=true
npm test                   # unit tests (Vitest)
npm run lint               # ESLint
npm run build              # production build into dist/client/browser
```

Its settings are in `src/client/src/environments/` (`environment.ts` for the published app, `environment.development.ts` for `npm start`).

**Screen tests** (Playwright, `src/client/e2e/`) run in Chromium on a desktop and a phone screen in English, and on a desktop in Polish (expected texts come from the translation files), against the local API, which must run in development-user mode (Docker running; `Auth__UseDevelopmentUser=true`, e.g. as an environment variable before `dotnet run --project src/SugarBags.Api --launch-profile https`). They start `npm run start:dev-user` themselves, or use the one already running, and delete the items they create. They do not run in CI yet.

```bash
cd src/client
npx playwright install chromium   # once
npm run e2e
```

```bash
docker compose exec postgres psql -U sugarbags -d sugarbags   # SQL prompt
docker compose down                                           # stop, keep the data
docker compose down -v                                        # stop and delete the local data
```

The scripts in `docker/postgres/init/` run only when the database is first created; after changing them, delete the data with `down -v`.

## Try the API

With the API running, open <https://localhost:7200/swagger> to browse it. To call it from there, switch on the development user (see "Sign-in"); otherwise requests need an access token.

```bash
# Add 10,000 made-up items (without photos) for performance checks; development only
dotnet run --project src/SugarBags.Api --launch-profile https -- seed
```

The seed adds to what is there. To start over with an empty database, run `docker compose down -v`, which deletes all local data.

Uploaded photos are indexed in the background by the running API, usually within seconds; the item shows `Pending`, `Indexed` or `Failed`. To index every photo again (for example after the model changed), run this while or before the API runs:

```bash
dotnet run --project src/SugarBags.Api --launch-profile https -- reindex
```

## Check for duplicates

`POST /api/duplicate-checks` takes a photo, a name or both (try it in `/swagger`). To have something to compare with, import a folder of photos as items while the API runs, or before starting it. `dotnet run` starts in the API's folder, so give the path from there:

```bash
dotnet run --project src/SugarBags.Api --launch-profile https -- import ../../testdata/gallery
```

For a performance check, `-- seed 10000 --photos` adds items with random search data (no image files, so do not re-index them).

## Deployment

Azure resources are described in [`infra/`](infra/README.md). GitHub Actions does the rest:

| Workflow | When | What it does |
|---|---|---|
| [`ci.yml`](.github/workflows/ci.yml) | Pull requests and branches other than `main`; called by the two below | Build and all tests |
| [`deploy-api.yml`](.github/workflows/deploy-api.yml) | Push to `main` | Tests, builds the container image, pushes it to `ghcr.io/<owner>/sugarbags-api` (tagged with the commit ID), puts it into the Container App and waits for `/health` |
| [`deploy-web.yml`](.github/workflows/deploy-web.yml) | Push to `main` | Tests, builds the Angular web app and uploads it to the Static Web App |

Both can also be started by hand (**Actions → the workflow → Run workflow**).

### GitHub secrets and variables

Set under **Settings → Secrets and variables → Actions** (plan step 25).

| Secret | Value |
|---|---|
| `AZURE_CLIENT_ID` | Application (client) ID of the deploy identity `github-sugarbags-deploy` |
| `AZURE_TENANT_ID` | Tenant ID of the **default** Azure directory (not the sign-in tenant) |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |
| `AZURE_STATIC_WEB_APPS_API_TOKEN` | Deployment token of the Static Web App |

| Variable | Value |
|---|---|
| `AZURE_RESOURCE_GROUP` | `rg-sugarbags` |
| `AZURE_CONTAINER_APP` | `sugarbags-api` |

The database strings are **not** needed in GitHub: they are secrets of the Container App.

The web app's production settings (the API's address and sign-in) are in `src/client/src/environments/environment-base.ts`; they are built into the app.

**Going back to the Blazor app** (possible until migration step NG10): `git revert <the "Step NG8" commit>` and `git push`; the workflow then publishes `src/SugarBags.Web` again. Sign-in, data and photos are not affected.

### The container image

```bash
docker build -t sugarbags-api .
```

The image contains the app, the embedding model and the native libraries, runs without root rights and listens on port 8080 (`GET /health`). It is public, so [`.dockerignore`](.dockerignore) lets in only what is listed there.

## Database migrations

The `dotnet ef` tool is pinned in `dotnet-tools.json`.

```bash
dotnet tool restore

# After changing the model
dotnet ef migrations add <Name> --project src/SugarBags.Infrastructure --startup-project src/SugarBags.Api --output-dir Persistence/Migrations

# Apply to the local database (the API also does this at startup)
dotnet ef database update --project src/SugarBags.Infrastructure --startup-project src/SugarBags.Api
```
