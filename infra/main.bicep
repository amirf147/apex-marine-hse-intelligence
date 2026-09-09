// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

targetScope = 'resourceGroup'

@description('Deployment environment name')
@allowed([
  'dev'
  'staging'
  'prod'
])
param environmentName string = 'dev'

@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Unique naming prefix for corporate resources (3-10 lowercase alphanumeric)')
param prefix string = 'apexhse'

var uniqueSuffix = take(uniqueString(resourceGroup().id), 5)
var baseName = '${prefix}${environmentName}${uniqueSuffix}'

// 1. Storage Account & Blob Containers
module storage 'modules/storage.bicep' = {
  name: 'storageDeployment'
  params: {
    location: location
    storageAccountName: take('${baseName}stg', 24)
  }
}

// 2. Azure AI Search (Free F1 SKU)
module search 'modules/search.bicep' = {
  name: 'searchDeployment'
  params: {
    location: location
    searchServiceName: '${baseName}-search'
  }
}

// 3. Application Insights & Log Analytics Workspace (1GB daily cap)
module appInsights 'modules/appinsights.bicep' = {
  name: 'appInsightsDeployment'
  params: {
    location: location
    appInsightsName: '${baseName}-ai'
    logAnalyticsWorkspaceName: '${baseName}-law'
  }
}

// 4. Serverless Consumption Function App (.NET 10 Isolated Worker)
module functions 'modules/functions.bicep' = {
  name: 'functionsDeployment'
  params: {
    location: location
    functionAppName: '${baseName}-func'
    hostingPlanName: '${baseName}-plan'
    storageConnectionString: storage.outputs.connectionString
    appInsightsConnectionString: appInsights.outputs.connectionString
    searchEndpoint: search.outputs.searchEndpoint
    searchApiKey: search.outputs.adminApiKey
    searchIndexName: 'apex-sop-index'
  }
}

// Outputs
output functionAppName string = functions.outputs.functionAppName
output httpIngestUrl string = functions.outputs.httpIngestUrl
output storageAccountName string = storage.outputs.storageAccountName
output searchEndpoint string = search.outputs.searchEndpoint
output appInsightsName string = appInsights.outputs.appInsightsName
