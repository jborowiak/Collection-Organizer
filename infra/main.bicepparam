// Settings of the deployment. This file is public: personal and secret values come from
// environment variables of the terminal that deploys (see README.md in this folder).
using 'main.bicep'

// The web app's own domain (docs/04-domain-plan.md).
param webDomain = 'sucrology.com'

param entraInstance = 'https://sugarbags.ciamlogin.com/'
param entraTenantId = '6da674f6-1fef-4b33-be68-3a3d5e41af50'
param apiClientId = '6b9f08e4-e64d-4df0-a07a-7d80baff9f40'

// Required: your own account ID.
param allowedAccountId = readEnvironmentVariable('SUGARBAGS_ACCOUNT_ID')

// Optional. A deployment writes these three again, so they must be given when deploying a second
// time: otherwise the secrets go back to "not-set" and the API back to the placeholder image.
param databaseConnectionString = readEnvironmentVariable('SUGARBAGS_DB_CONNECTION', '')
param databaseUrl = readEnvironmentVariable('SUGARBAGS_DB_URL', '')
param apiImage = readEnvironmentVariable('SUGARBAGS_API_IMAGE', '')
