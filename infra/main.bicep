// TripMate AI: everything Phase 1 needs on Azure, in one resource group.
//
//   App Service (API) -> Azure SQL, Blob Storage, Key Vault, Application Insights; email goes out over SMTP (e.g. Gmail)
//   Static Web App    -> the React site
//
// The API reaches Blob Storage and Key Vault with its managed identity, so no storage key exists anywhere. Secrets
// (database password, JWT key, Gemini key, SMTP password) live in Key Vault and the app reads them through Key Vault
// references.
//
// Deploy:  az deployment group create -g tripmate-rg-3052003 -f infra/main.bicep -p infra/main.bicepparam
// See docs/Azure-Deployment.md for the full steps.

targetScope = 'resourceGroup'

@description('Short name every resource starts with.')
param appName string = 'tripmate'

@description('Ends every resource name, so names are unique across Azure.')
param uniqueSuffix string = '3052003'

@description('Azure region for the resources.')
param location string = resourceGroup().location

@description('Static Web Apps are only offered in a few regions.')
@allowed(['westus2', 'centralus', 'eastus2', 'westeurope', 'eastasia'])
param staticWebAppLocation string = 'eastasia'

@description('App Service size. B1 is the cheapest that supports Always On.')
@allowed(['B1', 'B2', 'P0v3', 'P1v3'])
param appServiceSku string = 'B1'

@description('SQL database size (S0 = 10 DTU).')
@allowed(['Basic', 'S0', 'S1'])
param sqlSku string = 'S0'

@description('SQL administrator sign-in name.')
param sqlAdminLogin string = 'tripmateadmin'

@secure()
@description('SQL administrator password (at least 12 characters, mixed case, a number and a symbol).')
param sqlAdminPassword string

@secure()
@description('Signs access tokens. At least 32 characters.')
param jwtSigningKey string

@secure()
@description('Google Gemini API key for the itinerary and assistant.')
param geminiApiKey string

@description('SMTP server for invitation and password-reset emails. Gmail: smtp.gmail.com (port 587).')
param smtpHost string = 'smtp.gmail.com'

@description('SMTP sign-in name (for Gmail, the full address). Leave empty to send no email.')
param smtpUsername string = ''

@description('The From address. Defaults to the SMTP sign-in name.')
param smtpFromAddress string = ''

@secure()
@description('SMTP password (for Gmail, a 16-character App Password, not the account password).')
param smtpPassword string = ''

@description('Who gets alert emails (errors, slow responses, downtime). Leave empty for none.')
param alertEmail string = ''

@description('Your own domain for the site (https://app.example.com), allowed by CORS in addition to the Static Web App address. Optional.')
param customFrontendOrigin string = ''

@description('Time zone the daily invitation reminder runs in (IANA name). 06:00 happens in this zone.')
param reminderTimeZone string = 'Asia/Kolkata'

@description('When the invitation reminder runs: NCRONTAB "second minute hour day month weekday". Default is every day at 06:00.')
param reminderSchedule string = '0 0 6 * * *'

@description('Service Bus tier for the email queue. Basic is enough for a queue (a few cents a month); Standard (about 10 USD) only adds topics and more.')
@allowed(['Basic', 'Standard'])
param serviceBusSku string = 'Basic'

// ---- names (human readable, each ending in the suffix) ----
var logAnalyticsName = '${appName}-logs-${uniqueSuffix}'
var appInsightsName = '${appName}-insights-${uniqueSuffix}'
var storageName = '${appName}storage${uniqueSuffix}' // storage names allow only lowercase letters and digits
var keyVaultName = '${appName}-kv-${uniqueSuffix}'
var sqlServerName = '${appName}-sql-${uniqueSuffix}'
var sqlDatabaseName = '${appName}-db-${uniqueSuffix}'
var planName = '${appName}-plan-${uniqueSuffix}'
var webAppName = '${appName}-api-${uniqueSuffix}'
var functionAppName = '${appName}-func-${uniqueSuffix}'
var serviceBusName = '${appName}-bus-${uniqueSuffix}'
var serviceBusFqdn = '${serviceBusName}.servicebus.windows.net'
var staticWebAppName = '${appName}-web-${uniqueSuffix}'
var actionGroupName = '${appName}-alerts-${uniqueSuffix}'

// Built-in role ids.
var keyVaultSecretsUserRole = '4633458b-17de-408a-b874-0445c86b69e6'
var storageBlobDataContributorRole = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
// The Functions host keeps its timer lock and bookkeeping in the storage account, using its identity (no keys).
var storageBlobDataOwnerRole = 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
var storageQueueDataContributorRole = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
var storageTableDataContributorRole = '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
// Email queue: the API may only send to it, the function may only receive from it.
var serviceBusDataSenderRole = '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
var serviceBusDataReceiverRole = '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'

// ---- monitoring ----
resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
  }
}

// ---- file storage (photos and trip documents) ----
resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageName
  location: location
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false // sign-in with Entra ID (managed identity) only
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
  properties: {
    deleteRetentionPolicy: { enabled: true, days: 7 } // a deleted file can be recovered for a week
  }
}

resource uploadsContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: 'uploads'
  properties: { publicAccess: 'None' }
}

// ---- database ----
resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: sqlServerName
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sqlServer
  name: sqlDatabaseName
  location: location
  sku: { name: sqlSku }
}

// Lets Azure services (the web app, and pipeline runners) connect. Tighten with a private endpoint later.
resource allowAzureServices 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sqlServer
  name: 'AllowAzureServices'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

// ---- site ----
resource staticWebApp 'Microsoft.Web/staticSites@2023-12-01' = {
  name: staticWebAppName
  location: staticWebAppLocation
  sku: { name: 'Free', tier: 'Free' }
  properties: {}
}

// ---- secrets ----
resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

resource sqlConnectionSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'sql-connection-string'
  properties: {
    value: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${sqlDatabaseName};User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;MultipleActiveResultSets=True'
  }
}

resource jwtSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'jwt-signing-key'
  properties: { value: jwtSigningKey }
}

resource geminiSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'gemini-api-key'
  properties: { value: geminiApiKey }
}

resource smtpSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (!empty(smtpPassword)) {
  parent: keyVault
  name: 'smtp-password'
  properties: { value: smtpPassword }
}

// ---- API ----
resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: planName
  location: location
  kind: 'linux'
  sku: { name: appServiceSku }
  properties: { reserved: true }
}

var siteOrigin = 'https://${staticWebApp.properties.defaultHostname}'
var corsSettings = concat(
  [{ name: 'Cors__AllowedOrigins__0', value: siteOrigin }],
  empty(customFrontendOrigin) ? [] : [{ name: 'Cors__AllowedOrigins__1', value: customFrontendOrigin }]
)

// Email is sent only when an SMTP sign-in name is given. The password is a Key Vault reference.
var smtpSettings = empty(smtpUsername) ? [] : concat(
  [
    { name: 'Email__Smtp__Host', value: smtpHost }
    { name: 'Email__Smtp__Port', value: '587' }
    { name: 'Email__Smtp__Username', value: smtpUsername }
    { name: 'Email__Smtp__FromAddress', value: empty(smtpFromAddress) ? smtpUsername : smtpFromAddress }
  ],
  empty(smtpPassword) ? [] : [
    { name: 'Email__Smtp__Password', value: '@Microsoft.KeyVault(SecretUri=${!empty(smtpPassword) ? smtpSecret!.properties.secretUri : ''})' }
  ]
)

var baseSettings = [
  { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
  { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' } // real client IP and https behind the Azure front end
  { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
  { name: 'ConnectionStrings__DefaultConnection', value: '@Microsoft.KeyVault(SecretUri=${sqlConnectionSecret.properties.secretUri})' }
  { name: 'Jwt__SigningKey', value: '@Microsoft.KeyVault(SecretUri=${jwtSecret.properties.secretUri})' }
  { name: 'Gemini__ApiKey', value: '@Microsoft.KeyVault(SecretUri=${geminiSecret.properties.secretUri})' }
  { name: 'Frontend__BaseUrl', value: empty(customFrontendOrigin) ? siteOrigin : customFrontendOrigin } // links in emails
  // The site and the API are on different Azure domains, so the refresh cookie must be allowed across sites.
  { name: 'Auth__RefreshCookieSameSite', value: 'None' }
  { name: 'Storage__BlobServiceUri', value: storage.properties.primaryEndpoints.blob }
  { name: 'Storage__Container', value: uploadsContainer.name }
  // With this set the API only queues emails; the function sends them. Remove it to send directly from the API again.
  { name: 'ServiceBus__FullyQualifiedNamespace', value: serviceBusFqdn }
]

resource webApp 'Microsoft.Web/sites@2023-12-01' = {
  name: webAppName
  location: location
  kind: 'app,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: true
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      healthCheckPath: '/api/health'
      appSettings: concat(baseSettings, corsSettings, smtpSettings)
    }
  }
}

// ---- email queue: the API puts emails here, a function sends them (retries, then dead-letter) ----
resource serviceBus 'Microsoft.ServiceBus/namespaces@2021-11-01' = {
  name: serviceBusName
  location: location
  sku: { name: serviceBusSku, tier: serviceBusSku }
  properties: {
    disableLocalAuth: true // no access keys exist: only managed identities (and people with a role) can use it
  }
}

resource emailQueue 'Microsoft.ServiceBus/namespaces/queues@2021-11-01' = {
  parent: serviceBus
  name: 'email'
  properties: {
    maxDeliveryCount: 5 // a failing email is tried 5 times, then moved to the dead-letter queue
    lockDuration: 'PT1M'
    defaultMessageTimeToLive: 'P1D' // an email still undelivered after a day is no longer useful
    deadLetteringOnMessageExpiration: true
  }
}

resource apiSendsEmail 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: emailQueue
  name: guid(emailQueue.id, webApp.id, serviceBusDataSenderRole)
  properties: {
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', serviceBusDataSenderRole)
  }
}

resource functionReceivesEmail 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: emailQueue
  name: guid(emailQueue.id, functionApp.id, serviceBusDataReceiverRole)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', serviceBusDataReceiverRole)
  }
}

// ---- daily invitation reminder: a timer-triggered Function App on the same plan (no extra cost) ----
resource functionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: functionAppName
  location: location
  kind: 'functionapp,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNET-ISOLATED|10.0'
      alwaysOn: true // a timer only fires while the host is running
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      appSettings: concat(
        [
          { name: 'FUNCTIONS_EXTENSION_VERSION', value: '~4' }
          { name: 'FUNCTIONS_WORKER_RUNTIME', value: 'dotnet-isolated' }
          { name: 'AzureWebJobsStorage__accountName', value: storage.name }
          { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
          { name: 'WEBSITE_TIME_ZONE', value: reminderTimeZone }
          { name: 'ReminderSchedule', value: reminderSchedule }
          // The queue the SendEmail function listens to. Deliberately NOT ServiceBus__FullyQualifiedNamespace (that one makes the
          // API queue mail), so the function always sends over SMTP itself and can never queue its own mail in a loop.
          { name: 'ServiceBusConnection__fullyQualifiedNamespace', value: serviceBusFqdn }
          { name: 'ConnectionStrings__DefaultConnection', value: '@Microsoft.KeyVault(SecretUri=${sqlConnectionSecret.properties.secretUri})' }
          { name: 'Jwt__SigningKey', value: '@Microsoft.KeyVault(SecretUri=${jwtSecret.properties.secretUri})' }
          { name: 'Frontend__BaseUrl', value: empty(customFrontendOrigin) ? siteOrigin : customFrontendOrigin } // link in the reminder
        ],
        smtpSettings
      )
    }
  }
}

resource functionKeyVaultAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, functionApp.id, keyVaultSecretsUserRole)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRole)
  }
}

resource functionStorageBlob 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, functionApp.id, storageBlobDataOwnerRole)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataOwnerRole)
  }
}

resource functionStorageQueue 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, functionApp.id, storageQueueDataContributorRole)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageQueueDataContributorRole)
  }
}

resource functionStorageTable 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, functionApp.id, storageTableDataContributorRole)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageTableDataContributorRole)
  }
}

// ---- who may do what: the API's own identity, nothing broader ----
resource keyVaultAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, webApp.id, keyVaultSecretsUserRole)
  properties: {
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRole)
  }
}

resource storageAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, webApp.id, storageBlobDataContributorRole)
  properties: {
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributorRole)
  }
}

// ---- alerts ----
resource actionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: actionGroupName
  location: 'global'
  properties: {
    groupShortName: 'tripmate'
    enabled: true
    emailReceivers: empty(alertEmail) ? [] : [
      { name: 'owner', emailAddress: alertEmail, useCommonAlertSchema: true }
    ]
  }
}

// Pings /api/health from three places every 5 minutes.
resource healthTest 'Microsoft.Insights/webtests@2022-06-15' = {
  name: '${appName}-health-test-${uniqueSuffix}'
  location: location
  kind: 'standard'
  tags: { 'hidden-link:${appInsights.id}': 'Resource' }
  properties: {
    SyntheticMonitorId: '${appName}-health-test-${uniqueSuffix}'
    Name: 'API health'
    Enabled: true
    Frequency: 300
    Timeout: 30
    Kind: 'standard'
    RetryEnabled: true
    Locations: [
      { Id: 'apac-sg-sin-azr' }
      { Id: 'emea-nl-ams-azr' }
      { Id: 'us-va-ash-azr' }
    ]
    Request: {
      RequestUrl: 'https://${webApp.properties.defaultHostName}/api/health'
      HttpVerb: 'GET'
      ParseDependentRequests: false
    }
    ValidationRules: {
      ExpectedHttpStatusCode: 200
      SSLCheck: true
      SSLCertRemainingLifetimeCheck: 7
    }
  }
}

resource downAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${appName}-api-down-alert-${uniqueSuffix}'
  location: 'global'
  tags: {
    'hidden-link:${appInsights.id}': 'Resource'
    'hidden-link:${healthTest.id}': 'Resource'
  }
  properties: {
    description: 'The API health check is failing from two or more places.'
    severity: 1
    enabled: true
    scopes: [healthTest.id, appInsights.id]
    evaluationFrequency: 'PT1M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.WebtestLocationAvailabilityCriteria'
      webTestId: healthTest.id
      componentId: appInsights.id
      failedLocationCount: 2
    }
    actions: [{ actionGroupId: actionGroup.id }]
  }
}

resource errorsAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${appName}-api-errors-alert-${uniqueSuffix}'
  location: 'global'
  properties: {
    description: 'More than 5 server errors (HTTP 5xx) in 5 minutes.'
    severity: 2
    enabled: true
    scopes: [webApp.id]
    evaluationFrequency: 'PT1M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'Http5xx'
          criterionType: 'StaticThresholdCriterion'
          metricName: 'Http5xx'
          metricNamespace: 'Microsoft.Web/sites'
          operator: 'GreaterThan'
          threshold: 5
          timeAggregation: 'Total'
        }
      ]
    }
    actions: [{ actionGroupId: actionGroup.id }]
  }
}

resource slowAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${appName}-api-slow-alert-${uniqueSuffix}'
  location: 'global'
  properties: {
    description: 'Average response time above 3 seconds over 15 minutes.'
    severity: 3
    enabled: true
    scopes: [webApp.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'HttpResponseTime'
          criterionType: 'StaticThresholdCriterion'
          metricName: 'HttpResponseTime'
          metricNamespace: 'Microsoft.Web/sites'
          operator: 'GreaterThan'
          threshold: 3
          timeAggregation: 'Average'
        }
      ]
    }
    actions: [{ actionGroupId: actionGroup.id }]
  }
}

// ---- what the pipeline and the docs need ----
// Emails that failed all 5 attempts wait in the dead-letter queue: tell someone.
resource deadLetterAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${appName}-email-deadletter-alert-${uniqueSuffix}'
  location: 'global'
  properties: {
    description: 'An email could not be delivered after 5 attempts and is waiting in the dead-letter queue.'
    severity: 2
    enabled: true
    scopes: [serviceBus.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'DeadLetteredEmails'
          criterionType: 'StaticThresholdCriterion'
          metricName: 'DeadletteredMessages'
          metricNamespace: 'Microsoft.ServiceBus/namespaces'
          operator: 'GreaterThan'
          threshold: 0
          timeAggregation: 'Maximum'
        }
      ]
    }
    actions: [{ actionGroupId: actionGroup.id }]
  }
}

output webAppName string = webApp.name
output serviceBusName string = serviceBus.name
output functionAppName string = functionApp.name
output apiUrl string = 'https://${webApp.properties.defaultHostName}'
output staticWebAppName string = staticWebApp.name
output siteUrl string = siteOrigin
output sqlServerName string = sqlServer.name
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output sqlDatabaseName string = sqlDatabase.name
output keyVaultName string = keyVault.name
output storageAccountName string = storage.name
output appInsightsName string = appInsights.name
