# Azure infrastructure

[`main.bicep`](main.bicep) describes everything the app needs in Azure (architecture §8). [`main.bicepparam`](main.bicepparam) holds the settings.

| Resource | Name | Purpose |
|---|---|---|
| Storage account | `sugarbags…` (random ending) | Photo containers, indexing queues, file share `backups`; lifecycle rules |
| Log Analytics, Application Insights | `sugarbags-logs`, `sugarbags-insights` | Container logs |
| Container Apps environment | `sugarbags-env` | Runs the two containers below |
| Container App | `sugarbags-api` | The API, 0–1 replicas, managed identity |
| Container Apps job | `sugarbags-backup` | `pg_dump` every night at 02:00 UTC, kept 30 days |
| Static Web App (Free) | `sugarbags-web` | The web app |

Everything is in the resource group's region except the Static Web App (`eastus2`; it is offered in a few regions only, and its files are served worldwide).

## Own domain

`webDomain` in `main.bicepparam` (`sucrology.app`) lets the web app on that domain call the API, besides the Azure address. The template does **not** connect the domain: the DNS records, the custom domain on the Static Web App and the sign-in addresses are set by hand, see the [domain plan](../docs/04-domain-plan.md). After changing the value, [deploy again](#deploy-again-or-change-a-secret).

## Deploy (plan step 23)

Run these in **PowerShell**, in the repository root, in one terminal session. You need to be the owner of the subscription, because the deployment gives the API access to the storage account.

### 1. Sign in

```powershell
az login
az account set --subscription "<subscription ID>"
```

### 2. Give the personal and secret values

They stay in this terminal's memory: nothing is written to a file or to the command history.

```powershell
# Your account ID, from step 21.
$env:SUGARBAGS_ACCOUNT_ID = ((dotnet user-secrets list --project src/SugarBags.Api | Select-String '^Auth:AllowedAccountIds:0 ') -split ' = ')[1]

function Read-Secret($prompt) { [Net.NetworkCredential]::new('', (Read-Host $prompt -AsSecureString)).Password }
```

Get both database strings in the Neon console (**Connect**), then paste each at its prompt:

| Prompt | In Neon | Starts with |
|---|---|---|
| API | **Connection pooling on**, format **.NET** | `Host=` (the host name contains `-pooler`) |
| Backup | **Connection pooling off**, plain connection string | `postgresql://` (no `-pooler`) |

Copy only the string itself, without quotes, `psql` or a name in front of it.

```powershell
$env:SUGARBAGS_DB_CONNECTION = Read-Secret 'API connection string (.NET format, pooled)'
$env:SUGARBAGS_DB_URL = Read-Secret 'Backup database URL (postgresql://, direct)'

# Both must say True.
$env:SUGARBAGS_DB_CONNECTION -like 'Host=*'
$env:SUGARBAGS_DB_URL -like 'postgresql://*'
```

### 3. Preview

Lists what would be created and changes nothing. Expect only `Create` lines (and `Ignore` for the Entra tenant).

```powershell
az deployment group what-if --resource-group rg-sugarbags --parameters infra/main.bicepparam
```

### 4. Create

Takes a few minutes. It prints the outputs at the end: write down `apiUrl`, `staticWebAppUrl`, `staticWebAppName`, `containerAppName` and `storageAccountName` (none is secret).

```powershell
az deployment group create --resource-group rg-sugarbags --name sugarbags --parameters infra/main.bicepparam --query properties.outputs
```

To see them again:

```powershell
az deployment group show --resource-group rg-sugarbags --name sugarbags --query properties.outputs
```

### 5. Check the backup, then forget the values

This starts the backup job once, which also proves that its database URL works. (The database is empty until the API runs for the first time, so the dump is small.)

```powershell
az containerapp job start --resource-group rg-sugarbags --name sugarbags-backup
# Repeat after a minute until the status is Succeeded:
az containerapp job execution list --resource-group rg-sugarbags --name sugarbags-backup --query "[0].properties.status" --output tsv

Remove-Item Env:SUGARBAGS_ACCOUNT_ID, Env:SUGARBAGS_DB_CONNECTION, Env:SUGARBAGS_DB_URL
```

The API still runs a sample page until the first release (steps 24–26). Its database string is only tried then.

Now register the production addresses for sign-in (plan step 23, item 5).

## Deploy again, or change a secret

A deployment writes **all** settings again. So repeat step 2 (both secrets included), and once CI has deployed the real image, keep it:

```powershell
$env:SUGARBAGS_API_IMAGE = az containerapp show --resource-group rg-sugarbags --name sugarbags-api --query "properties.template.containers[0].image" --output tsv
```

Then run steps 3 and 4, and remove the variables (also `Env:SUGARBAGS_API_IMAGE`). After changing the API's connection string, restart it:

```powershell
$revision = az containerapp show --resource-group rg-sugarbags --name sugarbags-api --query properties.latestRevisionName --output tsv
az containerapp revision restart --resource-group rg-sugarbags --name sugarbags-api --revision $revision
```

The first deployment with the real image also adds the `/health` probes.

## If something fails

- **`RequestDisallowedByAzure` … region not accepting new customers** (Static Web App): choose another region by adding `--parameters staticWebAppLocation=centralus` (or `westus2`, `eastasia`) to the commands.
- **A provider is not registered:** `az provider register --namespace <name>` for `Microsoft.App`, `Microsoft.OperationalInsights`, `Microsoft.Insights`, `Microsoft.Storage` or `Microsoft.Web`, then try again after a few minutes.
- **The backup job fails:** read its log in the portal (**Container Apps Jobs → sugarbags-backup → Execution history**). A wrong URL is the usual reason.

## Restore a backup

Download a `.dump` file from the storage account's file share `backups`, then restore it into an empty database, for example the local one:

```powershell
docker compose exec postgres createdb -U sugarbags restored
docker compose cp .\sugarbags-<time>.dump postgres:/tmp/backup.dump
docker compose exec postgres pg_restore --no-owner --no-privileges --exit-on-error -U sugarbags -d restored /tmp/backup.dump
```

Photos are **not** in these dumps: they stay in the storage account.

## Delete everything

`az group delete --name rg-sugarbags` removes all resources, **including every photo and backup**. The link between the resource group and the Entra tenant is in it too, so only do this to give up the app.
