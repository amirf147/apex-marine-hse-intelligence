// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

@description('Location for Azure AI Search resource')
param location string

@description('Azure AI Search service name (globally unique, 2-60 alphanumeric lowercase)')
param searchServiceName string

resource searchService 'Microsoft.Search/searchServices@2023-11-01' = {
  name: searchServiceName
  location: location
  sku: {
    name: 'free'
  }
  properties: {
    replicaCount: 1
    partitionCount: 1
    hostingMode: 'default'
    publicNetworkAccess: 'enabled'
  }
}

output searchServiceId string = searchService.id
output searchServiceName string = searchService.name
output searchEndpoint string = 'https://${searchService.name}.search.windows.net'
#disable-next-line outputs-should-not-contain-secrets
output adminApiKey string = searchService.listAdminKeys().primaryKey
