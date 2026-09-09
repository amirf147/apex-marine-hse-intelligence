// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

@description('Location for Azure Function App resources')
param location string

@description('Function App name (globally unique)')
param functionAppName string

@description('App Service Consumption hosting plan name')
param hostingPlanName string

@description('Azure Storage connection string for Functions runtime and queue triggers')
@secure()
param storageConnectionString string

@description('Application Insights connection string')
@secure()
param appInsightsConnectionString string

@description('Azure AI Search endpoint URL')
param searchEndpoint string

@description('Azure AI Search Admin API Key')
@secure()
param searchApiKey string

@description('Azure AI Search Index Name')
param searchIndexName string = 'apex-sop-index'

resource hostingPlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: hostingPlanName
  location: location
  sku: {
    name: 'Y1'
    tier: 'Dynamic'
  }
  properties: {
    reserved: false
  }
}

resource functionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: functionAppName
  location: location
  kind: 'functionapp'
  properties: {
    serverFarmId: hostingPlan.id
    httpsOnly: true
    siteConfig: {
      netFrameworkVersion: 'v10.0'
      use32BitWorkerProcess: false
      appSettings: [
        {
          name: 'AzureWebJobsStorage'
          value: storageConnectionString
        }
        {
          name: 'FUNCTIONS_EXTENSION_VERSION'
          value: '~4'
        }
        {
          name: 'FUNCTIONS_WORKER_RUNTIME'
          value: 'dotnet-isolated'
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsightsConnectionString
        }
        {
          name: 'AzureBlobStorageConnectionString'
          value: storageConnectionString
        }
        {
          name: 'AzureAiSearchEndpoint'
          value: searchEndpoint
        }
        {
          name: 'AzureAiSearchApiKey'
          value: searchApiKey
        }
        {
          name: 'AzureAiSearchIndexName'
          value: searchIndexName
        }
      ]
    }
  }
}

output functionAppId string = functionApp.id
output functionAppName string = functionApp.name
output defaultHostName string = functionApp.properties.defaultHostName
output httpIngestUrl string = 'https://${functionApp.properties.defaultHostName}/api/observations/ingest'
