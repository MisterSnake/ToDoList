// Every Azure resource of Task Manager, deployed to one resource group.
// Each one is set up to stay within a free offer: see "Cost safeguards" in the README before changing a SKU.
// The one Log Analytics workspace stores application telemetry only, and is capped per day.

@description('Short name that the resource names are built from.')
@minLength(3)
@maxLength(16)
param namePrefix string = 'taskmanager'

param location string = 'centralus'

@description('Container image of the API, including its tag.')
param apiImage string

@description('Object id of the service principal that deploys. It administers the database and runs the migrations.')
param deploymentPrincipalObjectId string

@description('Name of the service principal that deploys.')
param deploymentPrincipalName string

param tenantId string = subscription().tenantId

@description('Base64 key that signs access tokens. Changing it signs everybody out.')
@secure()
param jwtSigningKey string

@description('Base64 pepper of the password hashes. Changing it makes every stored password unusable.')
@secure()
param passwordPepper string

var databaseName = 'taskmanager'
var apiPort = 8080
var sqlServerName = 'sql-${namePrefix}-${uniqueString(resourceGroup().id)}'
// Monitoring Metrics Publisher: can send telemetry and metrics, and cannot read anything.
var monitoringMetricsPublisherRoleId = '3913510d-42f4-4e42-8a64-420c390055eb'

resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: sqlServerName
  location: location
  properties: {
    // Entra identities only: there is no database password anywhere.
    administrators: {
      administratorType: 'ActiveDirectory'
      principalType: 'Application'
      login: deploymentPrincipalName
      sid: deploymentPrincipalObjectId
      tenantId: tenantId
      azureADOnlyAuthentication: true
    }
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }

  // The range 0.0.0.0 means "Azure services". The Container Apps environment has no fixed outbound address.
  resource allowAzureServices 'firewallRules' = {
    name: 'AllowAllWindowsAzureIps'
    properties: {
      startIpAddress: '0.0.0.0'
      endIpAddress: '0.0.0.0'
    }
  }

  resource database 'databases' = {
    name: databaseName
    location: location
    sku: {
      name: 'GP_S_Gen5'
      tier: 'GeneralPurpose'
      family: 'Gen5'
      capacity: 2
    }
    properties: {
      // The free offer. When its monthly amount is used up the database pauses instead of being billed.
      useFreeLimit: true
      freeLimitExhaustionBehavior: 'AutoPause'
      autoPauseDelay: 60
      minCapacity: json('0.5')
      maxSizeBytes: 34359738368
      requestedBackupStorageRedundancy: 'Local'
    }
  }
}

// Separate from the app, so that it exists before it: the database user is created for it.
resource apiIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${namePrefix}-api'
  location: location
}

resource staticWebApp 'Microsoft.Web/staticSites@2024-04-01' = {
  name: 'swa-${namePrefix}'
  location: location
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  // Not linked to a repository: the pipeline uploads the built files.
  properties: {}
}

// The only log storage, and only for application telemetry. 0.15 GB a day over a 31-day month stays under the free
// 5 GB a month, and the cap stops collecting for the rest of the day instead of billing. Do not raise it: see
// "Cost safeguards" in the README.
resource logWorkspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${namePrefix}'
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    // Within the free retention period.
    retentionInDays: 30
    workspaceCapping: {
      dailyQuotaGb: json('0.15')
    }
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-${namePrefix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logWorkspace.id
    IngestionMode: 'LogAnalytics'
    // Ingestion requires an Entra token, so the connection string alone cannot be used to send data.
    DisableLocalAuth: true
  }
}

// Lets the API, and nobody else, send telemetry. It cannot read it back.
resource apiSendsTelemetry 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: appInsights
  name: guid(appInsights.id, apiIdentity.id, monitoringMetricsPublisherRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', monitoringMetricsPublisherRoleId)
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// No log destination: console and system output is not stored a second time. Log streaming still works.
resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'cae-${namePrefix}'
  location: location
  properties: {}
}

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'ca-${namePrefix}-api'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${apiIdentity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: apiPort
        // Plain HTTP is redirected to HTTPS.
        allowInsecure: false
      }
      secrets: [
        { name: 'jwt-signing-key', value: jwtSigningKey }
        { name: 'password-pepper', value: passwordPepper }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
            // Safe only while the platform's proxy is the sole way to reach the app.
            { name: 'ForwardedHeaders__TrustAllProxies', value: 'true' }
            { name: 'Cors__AllowedOrigins__0', value: 'https://${staticWebApp.properties.defaultHostname}' }
            {
              name: 'ConnectionStrings__Default'
              // Connect Timeout=60: a paused database holds the login while it resumes, which can take longer than
              // the 15-second default. The retry settings assume it; see RetryBudgetTests (240 s ingress limit).
              value: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${databaseName};Authentication=Active Directory Managed Identity;User Id=${apiIdentity.properties.clientId};Encrypt=True;Connect Timeout=60;'
            }
            // An address only: with local authentication disabled it cannot be used to send data.
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
            { name: 'AzureMonitor__ManagedIdentityClientId', value: apiIdentity.properties.clientId }
            { name: 'Jwt__SigningKey', secretRef: 'jwt-signing-key' }
            { name: 'PasswordHashing__Pepper', secretRef: 'password-pepper' }
          ]
          // TCP, not /health: that endpoint queries the database, which would then never pause.
          probes: [
            { type: 'Startup', tcpSocket: { port: apiPort }, periodSeconds: 5, failureThreshold: 30 }
            { type: 'Liveness', tcpSocket: { port: apiPort }, periodSeconds: 10 }
            { type: 'Readiness', tcpSocket: { port: apiPort }, periodSeconds: 5 }
          ]
        }
      ]
      scale: {
        // Zero when idle. One at most, which also keeps the in-memory rate limiter correct.
        minReplicas: 0
        maxReplicas: 1
        rules: [
          { name: 'http', http: { metadata: { concurrentRequests: '50' } } }
        ]
      }
    }
  }
}

output apiName string = api.name
output apiFqdn string = api.properties.configuration.ingress.fqdn
output staticWebAppName string = staticWebApp.name
output staticWebAppHostName string = staticWebApp.properties.defaultHostname
output sqlServerName string = sqlServer.name
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = databaseName
output appInsightsName string = appInsights.name
output apiIdentityName string = apiIdentity.name
output apiIdentityClientId string = apiIdentity.properties.clientId
