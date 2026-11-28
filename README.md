# Collection-Organizer

Sugar Bag Collection Organizer — catalogue a sugar-bag collection with photos and check whether a bag is already in the collection before adding it, using photo-based duplicate detection.

See [`docs/01-requirements.md`](docs/01-requirements.md), [`docs/02-architecture.md`](docs/02-architecture.md) and [`docs/03-mvp-plan.md`](docs/03-mvp-plan.md) for requirements, architecture and the implementation plan.

## How to build

```bash
dotnet build
dotnet test
```

Requires the .NET 10 SDK.

## Run locally

Requires Docker Desktop (running). Local development uses its own database and storage emulator; it never touches the deployed data.

```bash
# 1. Start PostgreSQL (with pgvector) and Azurite (Azure Storage emulator)
docker compose up -d --wait

# 2. Once per computer: trust the local HTTPS certificate
dotnet dev-certs https --trust

# 3. Run the API (https://localhost:7200) and, in a second terminal, the Web app (https://localhost:7100)
dotnet run --project src/SugarBags.Api --launch-profile https
dotnet run --project src/SugarBags.Web --launch-profile https
```

The API does not use the database or storage yet (plan step 11).

| Service | Address | Credentials (local dummies) |
|---|---|---|
| PostgreSQL 18 | `127.0.0.1:5432`, database `sugarbags` | `sugarbags` / `sugarbags_local` |
| Azurite blobs / queues | `127.0.0.1:10000` / `10001` | `UseDevelopmentStorage=true` |

The API reads these from `src/SugarBags.Api/appsettings.Development.json`.

```bash
docker compose exec postgres psql -U sugarbags -d sugarbags   # SQL prompt
docker compose down                                           # stop, keep the data
docker compose down -v                                        # stop and delete the local data
```

The scripts in `docker/postgres/init/` run only when the database is first created; after changing them, delete the data with `down -v`.
