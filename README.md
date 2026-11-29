# Collection-Organizer

Sugar Bag Collection Organizer — catalogue a sugar-bag collection with photos and check whether a bag is already in the collection before adding it, using photo-based duplicate detection.

See [`docs/01-requirements.md`](docs/01-requirements.md), [`docs/02-architecture.md`](docs/02-architecture.md) and [`docs/03-mvp-plan.md`](docs/03-mvp-plan.md) for requirements, architecture and the implementation plan.

## How to build

```bash
dotnet build
dotnet test
```

Requires the .NET 10 SDK. Some tests start their own database and storage emulator, so Docker Desktop must be running.

## Run locally

Requires Docker Desktop (running) and the embedding model (`tools/get-model.ps1` or `tools/get-model.sh`, once). Local development uses its own database and storage emulator; it never touches the deployed data.

```bash
# 1. Start PostgreSQL (with pgvector) and Azurite (Azure Storage emulator)
docker compose up -d --wait

# 2. Once per computer: trust the local HTTPS certificate
dotnet dev-certs https --trust

# 3. Run the API (https://localhost:7200) and, in a second terminal, the Web app (https://localhost:7100)
dotnet run --project src/SugarBags.Api --launch-profile https
dotnet run --project src/SugarBags.Web --launch-profile https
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

**To work without sign-in** (development only), set `Auth:UseDevelopmentUser` to `true` in both `src/SugarBags.Api/appsettings.Development.json` and `src/SugarBags.Web/wwwroot/appsettings.Development.json`. Everything then runs as one fixed local user. The commands `seed` and `import` always add to that user's collection, so you see their items only this way.

## The web app

Open <https://localhost:7100>. The home page shows how many bags the collection holds, read from the API, so the API must be running too. The app finds the API through `Api:BaseUrl` in `src/SugarBags.Web/wwwroot/appsettings.Development.json`; the API accepts calls only from the origins listed in its `Cors:AllowedOrigins`.

To have something to browse, add made-up items (`-- seed`) and import photos (`-- import`, see below). The app is a PWA: in Chrome or Edge, the install icon in the address bar (or the menu's "Install app") adds it like an installed program. To try it on a phone-sized screen, use the browser's device toolbar (F12, then Ctrl+Shift+M). During development the service worker caches nothing, so changes show on reload.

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

## Database migrations

The `dotnet ef` tool is pinned in `dotnet-tools.json`.

```bash
dotnet tool restore

# After changing the model
dotnet ef migrations add <Name> --project src/SugarBags.Infrastructure --startup-project src/SugarBags.Api --output-dir Persistence/Migrations

# Apply to the local database (the API also does this at startup)
dotnet ef database update --project src/SugarBags.Infrastructure --startup-project src/SugarBags.Api
```
