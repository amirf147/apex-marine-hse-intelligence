# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi

<#
.SYNOPSIS
    Automated zero-cost Azure Infrastructure Deployment for Apex Maritime HSE Intelligence.
.DESCRIPTION
    Deploys the modular Bicep templates into a specified Azure Resource Group.
    Provisions Consumption Function App (.NET 10), Azure Storage, Free AI Search,
    and Log Analytics with zero-charge guardrails.
.PARAMETER ResourceGroupName
    Name of the target Azure Resource Group. Default: 'rg-apex-hse-dev'
.PARAMETER Location
    Azure region for deployment. Default: 'westeurope'
.PARAMETER Environment
    Environment name ('dev', 'staging', 'prod'). Default: 'dev'
#>

[CmdletBinding()]
param (
    [string]$ResourceGroupName = "rg-apex-hse-dev",
    [string]$Location = "swedencentral",
    [string]$Environment = "dev"
)

$ErrorActionPreference = "Stop"

Write-Host "================================================================================" -ForegroundColor Cyan
Write-Host "   Apex Maritime HSE INTELLIGENCE PIPELINE: ZERO-COST AZURE CLOUD DEPLOYMENT            " -ForegroundColor Cyan
Write-Host "================================================================================" -ForegroundColor Cyan

# 1. Check Azure CLI Availability
if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    Write-Error "Azure CLI ('az') is not installed or not in PATH. Please install Azure CLI."
    exit 1
}

# 2. Check Authentication
Write-Host "[1/5] Verifying Azure authentication..." -ForegroundColor Yellow
$account = az account show --output json 2>$null | ConvertFrom-Json
if (-not $account) {
    Write-Host "No active Azure login session. Initiating 'az login'..." -ForegroundColor Yellow
    az login --output none
    $account = az account show --output json | ConvertFrom-Json
}
Write-Host "Active Subscription: $($account.name) ($($account.id))" -ForegroundColor Green

# 3. Create Resource Group
Write-Host "[2/5] Ensuring Resource Group '$ResourceGroupName' exists in '$Location'..." -ForegroundColor Yellow
az group create --name $ResourceGroupName --location $Location --output none
Write-Host "Resource Group '$ResourceGroupName' ready." -ForegroundColor Green

# 4. Validate Bicep Template
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptRoot
$bicepPath = Join-Path $repoRoot "infra" "main.bicep"
$paramPath = Join-Path $repoRoot "infra" "parameters.json"

Write-Host "[3/5] Validating Bicep deployment template: $bicepPath..." -ForegroundColor Yellow
az deployment group validate `
    --resource-group $ResourceGroupName `
    --template-file $bicepPath `
    --parameters $paramPath `
    --parameters environmentName=$Environment `
    --output table

if ($LASTEXITCODE -ne 0) {
    Write-Error "Bicep template validation failed."
    exit 1
}
Write-Host "Bicep template validated successfully." -ForegroundColor Green

# 5. Execute Deployment
Write-Host "[4/5] Executing Azure Bicep provisioning..." -ForegroundColor Yellow
$deployment = az deployment group create `
    --resource-group $ResourceGroupName `
    --name "apex-hse-$Environment-$((Get-Date).ToString('yyyyMMdd-HHmmss'))" `
    --template-file $bicepPath `
    --parameters $paramPath `
    --parameters environmentName=$Environment `
    --output json | ConvertFrom-Json

Write-Host "================================================================================" -ForegroundColor Green
Write-Host "   DEPLOYMENT SUCCEEDED                                                         " -ForegroundColor Green
Write-Host "================================================================================" -ForegroundColor Green

$outputs = $deployment.properties.outputs
Write-Host "Function App:      $($outputs.functionAppName.value)" -ForegroundColor White
Write-Host "HTTP Ingest URL:   $($outputs.httpIngestUrl.value)" -ForegroundColor White
Write-Host "Storage Account:   $($outputs.storageAccountName.value)" -ForegroundColor White
Write-Host "Search Endpoint:   $($outputs.searchEndpoint.value)" -ForegroundColor White
Write-Host "App Insights:      $($outputs.appInsightsName.value)" -ForegroundColor White
Write-Host "================================================================================" -ForegroundColor Cyan
