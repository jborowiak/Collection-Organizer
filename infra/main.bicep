// All Azure resources of the app (architecture §8). Deployed into an existing resource group;
// see README.md in this folder for the commands.

targetScope = 'resourceGroup'

@description('Region of everything except the Static Web App.')
param location string = resourceGroup().location

@description('Region of the Static Web App, offered in a few regions only; its files are served worldwide. West Europe took no new customers in November 2026.')
@allowed(['westeurope', 'centralus', 'eastus2', 'westus2', 'eastasia'])
param staticWebAppLocation string = 'eastus2'

// ---- web address (docs/04-domain-plan.md)

@description('Own domain of the web app, e.g. "example.com", connected to the Static Web App by hand. The API then allows it besides the Azure address. Empty: the Azure address only.')
param webDomain string = ''

// ---- sign-in (plan step 19; none of these values is secret)

@description('Address of the Entra external tenant, ending in "/".')
param entraInstance string

param entraTenantId string

@description('Client ID of the "SugarBags API" app registration.')
param apiClientId string

@description('Account ID (oid) of the only account that may use the app (plan step 21).')
@minLength(36)
param allowedAccountId string

// ---- secrets: leave empty for the first deployment and set them afterwards

@description('Database connection string for the API, in the .NET format ("Host=...;Password=...").')
@secure()
param databaseConnectionString string = ''

@description('Database address for the backup job, in the URL format ("postgresql://...").')
@secure()
param databaseUrl string = ''

// ---- containers

@description('Image of the API. Empty runs a placeholder until CI has built the real one.')
param apiImage string = ''

@description('Processors of the API. A duplicate check uses all of them.')
param apiCpu string = '2'

param apiMemory string = '4Gi'

@description('Major version of the database, so that pg_dump matches it.')
param postgresVersion string = '18'

@description('When the backup runs (cron, UTC).')
param backupSchedule string = '0 2 * * *'

@description('Dumps older than this many days are deleted.')
@minValue(1)
param backupRetentionDays int = 30

// A public sample that listens on the same port as the API.
var placeholderImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'
var usePlaceholder = empty(apiImage) || apiImage == placeholderImage
var image = usePlaceholder ? placeholderImage : apiImage
// A secret must have a value; this one makes a forgotten secret easy to recognize.
var unset = 'not-set'
// The addresses whose pages may call the API from a browser. "www" needs none: it only redirects.
var ownDomainSettings = empty(webDomain)
  ? []
  : [{ name: 'Cors__AllowedOrigins__1', value: 'https://${webDomain}' }]
var apiPort = 8080
var suffix = uniqueString(resourceGroup().id)
var containers = ['originals', 'normalized', 'thumbnails', 'keypoints', 'queries']
var queues = ['index-photo', 'index-photo-poison']
var shareName = 'backups'

// Built-in roles.
var blobDataContributor = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe' // includes user delegation keys for read addresses
var queueDataContributor = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'

// ------------------------------------------------------------------------------------------------
// Storage: photos, the indexing queue and the database backups.

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: 'sugarbags${suffix}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    accessTier: 'Hot'
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    allowBlobPublicAccess: false
    // The Azure Files mount of the backup job needs the account key. The API does not use it.
    allowSharedKeyAccess: true
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource blobContainers 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = [
  for name in containers: {
    parent: blobService
    name: name
    properties: {
      publicAccess: 'None'
    }
  }
]

resource lifecycle 'Microsoft.Storage/storageAccounts/managementPolicies@2023-05-01' = {
  parent: storage
  name: 'default'
  dependsOn: [blobContainers]
  properties: {
    policy: {
      rules: [
        {
          name: 'delete-query-photos'
          enabled: true
          type: 'Lifecycle'
          definition: {
            filters: {
              blobTypes: ['blockBlob']
              prefixMatch: ['queries/']
            }
            actions: {
              baseBlob: {
                delete: {
                  daysAfterModificationGreaterThan: 7
                }
              }
            }
          }
        }
        {
          // Originals are read only for indexing and zooming: cheaper to keep in the Cool tier.
          name: 'cool-originals'
          enabled: true
          type: 'Lifecycle'
          definition: {
            filters: {
              blobTypes: ['blockBlob']
              prefixMatch: ['originals/']
            }
            actions: {
              baseBlob: {
                tierToCool: {
                  daysAfterModificationGreaterThan: 30
                }
              }
            }
          }
        }
      ]
    }
  }
}

resource queueService 'Microsoft.Storage/storageAccounts/queueServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource storageQueues 'Microsoft.Storage/storageAccounts/queueServices/queues@2023-05-01' = [
  for name in queues: {
    parent: queueService
    name: name
  }
]

resource fileService 'Microsoft.Storage/storageAccounts/fileServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource backupShare 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-05-01' = {
  parent: fileService
  name: shareName
  properties: {
    shareQuota: 5 // GiB
  }
}

// ------------------------------------------------------------------------------------------------
// Logs and monitoring.

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'sugarbags-logs'
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
    // A limit on the cost of a runaway log.
    workspaceCapping: {
      dailyQuotaGb: 1
    }
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'sugarbags-insights'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

// ------------------------------------------------------------------------------------------------
// Web app.

resource web 'Microsoft.Web/staticSites@2023-12-01' = {
  name: 'sugarbags-web'
  location: staticWebAppLocation
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  // Published by a GitHub workflow with the deployment token (plan step 24), not linked to a repository.
  properties: {}
}

// ------------------------------------------------------------------------------------------------
// API and backup job.

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'sugarbags-env'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
      }
    ]
  }
}

resource backupStorage 'Microsoft.App/managedEnvironments/storages@2024-03-01' = {
  parent: environment
  name: shareName
  properties: {
    azureFile: {
      accountName: storage.name
      accountKey: storage.listKeys().keys[0].value
      shareName: backupShare.name
      accessMode: 'ReadWrite'
    }
  }
}

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'sugarbags-api'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    environmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: apiPort
        transport: 'auto'
        allowInsecure: false
      }
      secrets: [
        {
          name: 'database-connection'
          value: empty(databaseConnectionString) ? unset : databaseConnectionString
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: image
          resources: {
            cpu: json(apiCpu)
            memory: apiMemory
          }
          env: concat([
            { name: 'ConnectionStrings__Database', secretRef: 'database-connection' }
            // Addresses only: the app signs in to storage with its managed identity.
            { name: 'Storage__BlobServiceUri', value: storage.properties.primaryEndpoints.blob }
            { name: 'Storage__QueueServiceUri', value: storage.properties.primaryEndpoints.queue }
            { name: 'AzureAd__Instance', value: entraInstance }
            { name: 'AzureAd__TenantId', value: entraTenantId }
            { name: 'AzureAd__ClientId', value: apiClientId }
            { name: 'Auth__AllowedAccountIds__0', value: allowedAccountId }
            { name: 'Cors__AllowedOrigins__0', value: 'https://${web.properties.defaultHostname}' }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
          ], ownDomainSettings)
          // The placeholder has no /health; without probes here, Azure checks that the port answers.
          probes: usePlaceholder ? [] : [
            {
              // Time for a cold start: loading the model and applying migrations.
              type: 'Startup'
              httpGet: { path: '/health', port: apiPort }
              periodSeconds: 5
              failureThreshold: 48
            }
            {
              // /health leaves the database alone, so probing does not keep it awake.
              type: 'Liveness'
              httpGet: { path: '/health', port: apiPort }
              periodSeconds: 30
              failureThreshold: 3
            }
          ]
        }
      ]
      // One replica at most: the API applies database migrations when it starts.
      scale: {
        minReplicas: 0
        maxReplicas: 1
      }
    }
  }
}

resource apiBlobAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, api.id, blobDataContributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataContributor)
    principalId: api.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource apiQueueAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, api.id, queueDataContributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', queueDataContributor)
    principalId: api.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// The dump is written under a temporary name and renamed when complete. Old dumps are deleted only
// after a new one exists, so a failing backup never removes the last good ones.
var backupScript = '''
set -eu
rm -f /backups/*.partial
file="/backups/sugarbags-$(date -u +%Y%m%dT%H%M%SZ).dump"
pg_dump --format=custom --no-owner --dbname="$DATABASE_URL" --file="$file.partial"
pg_restore --list "$file.partial" > /dev/null
mv "$file.partial" "$file"
echo "Wrote $file ($(du -h "$file" | cut -f1))"
find /backups -maxdepth 1 -name 'sugarbags-*.dump' -mtime +"$RETENTION_DAYS" -print -delete
'''

resource backup 'Microsoft.App/jobs@2024-03-01' = {
  name: 'sugarbags-backup'
  location: location
  dependsOn: [backupStorage]
  properties: {
    environmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Schedule'
      scheduleTriggerConfig: {
        cronExpression: backupSchedule
        parallelism: 1
        replicaCompletionCount: 1
      }
      replicaTimeout: 1800 // seconds
      replicaRetryLimit: 1
      secrets: [
        {
          name: 'database-url'
          value: empty(databaseUrl) ? unset : databaseUrl
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'pg-dump'
          image: 'docker.io/library/postgres:${postgresVersion}'
          // Line endings: a checkout on Windows must not put carriage returns into the script.
          command: ['/bin/sh', '-c', replace(backupScript, '\r', '')]
          env: [
            { name: 'DATABASE_URL', secretRef: 'database-url' }
            { name: 'RETENTION_DAYS', value: string(backupRetentionDays) }
          ]
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          volumeMounts: [
            { volumeName: shareName, mountPath: '/backups' }
          ]
        }
      ]
      volumes: [
        { name: shareName, storageType: 'AzureFile', storageName: shareName }
      ]
    }
  }
}

// ------------------------------------------------------------------------------------------------
// Values for the next plan steps; none is secret.

output apiUrl string = 'https://${api.properties.configuration.ingress.fqdn}'
output staticWebAppUrl string = 'https://${web.properties.defaultHostname}'
output staticWebAppName string = web.name
output containerAppName string = api.name
output backupJobName string = backup.name
output storageAccountName string = storage.name
