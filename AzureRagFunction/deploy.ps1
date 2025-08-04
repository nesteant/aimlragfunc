# Azure Function App Deployment Script (PowerShell)
# This script deploys the .NET Azure Function and updates app settings from local.settings.json

param(
    [Parameter(Mandatory=$false)]
    [string]$ResourceGroup = "",
    
    [Parameter(Mandatory=$false)]
    [string]$FunctionAppName = "",
    
    [Parameter(Mandatory=$false)]
    [string]$StorageAccount = "",
    
    [Parameter(Mandatory=$false)]
    [string]$Location = "eastus",
    
    [Parameter(Mandatory=$false)]
    [switch]$Help
)

# Colors for output
$ColorInfo = "Cyan"
$ColorSuccess = "Green"
$ColorWarning = "Yellow"
$ColorError = "Red"

function Write-Status {
    param([string]$Message)
    Write-Host "[INFO] $Message" -ForegroundColor $ColorInfo
}

function Write-Success {
    param([string]$Message)
    Write-Host "[SUCCESS] $Message" -ForegroundColor $ColorSuccess
}

function Write-Warning {
    param([string]$Message)
    Write-Host "[WARNING] $Message" -ForegroundColor $ColorWarning
}

function Write-Error {
    param([string]$Message)
    Write-Host "[ERROR] $Message" -ForegroundColor $ColorError
}

if ($Help) {
    Write-Host "Azure Function Deployment Script"
    Write-Host ""
    Write-Host "Usage: .\deploy.ps1 [OPTIONS]"
    Write-Host ""
    Write-Host "Parameters:"
    Write-Host "  -ResourceGroup     Resource group name"
    Write-Host "  -FunctionAppName   Function app name"
    Write-Host "  -StorageAccount    Storage account name"
    Write-Host "  -Location          Azure region (default: eastus)"
    Write-Host "  -Help              Show this help message"
    Write-Host ""
    Write-Host "Example:"
    Write-Host "  .\deploy.ps1 -ResourceGroup 'rg-rag-function' -FunctionAppName 'func-rag-ai-app' -StorageAccount 'stragfunction123'"
    exit 0
}

# Read from config file if parameters not provided
if (Test-Path "deploy-config.json") {
    $config = Get-Content "deploy-config.json" | ConvertFrom-Json
    
    if ([string]::IsNullOrEmpty($ResourceGroup)) { $ResourceGroup = $config.resourceGroup }
    if ([string]::IsNullOrEmpty($FunctionAppName)) { $FunctionAppName = $config.functionAppName }
    if ([string]::IsNullOrEmpty($StorageAccount)) { $StorageAccount = $config.storageAccount }
    if ([string]::IsNullOrEmpty($Location)) { $Location = $config.location }
}

# Validate required parameters
if ([string]::IsNullOrEmpty($ResourceGroup) -or [string]::IsNullOrEmpty($FunctionAppName) -or [string]::IsNullOrEmpty($StorageAccount)) {
    Write-Error "Missing required parameters. Please provide:"
    Write-Host "  ResourceGroup: $ResourceGroup"
    Write-Host "  FunctionAppName: $FunctionAppName"
    Write-Host "  StorageAccount: $StorageAccount"
    Write-Host ""
    Write-Host "Use .\deploy.ps1 -Help for more information"
    exit 1
}

Write-Status "Starting deployment..."
Write-Status "Resource Group: $ResourceGroup"
Write-Status "Function App: $FunctionAppName"
Write-Status "Storage Account: $StorageAccount"
Write-Status "Location: $Location"

# Check prerequisites
Write-Status "Checking prerequisites..."

if (!(Get-Command "az" -ErrorAction SilentlyContinue)) {
    Write-Error "Azure CLI is not installed. Please install it first."
    exit 1
}

if (!(Get-Command "dotnet" -ErrorAction SilentlyContinue)) {
    Write-Error ".NET SDK is not installed. Please install it first."
    exit 1
}

if (!(Get-Command "func" -ErrorAction SilentlyContinue)) {
    Write-Error "Azure Functions Core Tools is not installed. Please install it first."
    exit 1
}

if (!(Test-Path "local.settings.json")) {
    Write-Error "local.settings.json file not found in current directory."
    exit 1
}

Write-Success "All prerequisites met."

# Check Azure CLI login
Write-Status "Checking Azure CLI login status..."
try {
    $account = az account show | ConvertFrom-Json
    Write-Success "Logged in as: $($account.user.name)"
}
catch {
    Write-Warning "Not logged in to Azure CLI. Please login."
    az login
}

# Create resource group if it doesn't exist
Write-Status "Ensuring resource group exists..."
$rgExists = az group exists --name $ResourceGroup
if ($rgExists -eq "false") {
    Write-Status "Creating resource group: $ResourceGroup"
    az group create --name $ResourceGroup --location $Location --output none
    Write-Success "Resource group created."
} else {
    Write-Success "Resource group already exists."
}

# Create storage account if it doesn't exist
Write-Status "Ensuring storage account exists..."
try {
    az storage account show --name $StorageAccount --resource-group $ResourceGroup --output none 2>$null
    Write-Success "Storage account already exists."
}
catch {
    Write-Status "Creating storage account: $StorageAccount"
    az storage account create `
        --name $StorageAccount `
        --resource-group $ResourceGroup `
        --location $Location `
        --sku Standard_LRS `
        --kind StorageV2 `
        --output none
    Write-Success "Storage account created."
}

# Create function app if it doesn't exist
Write-Status "Ensuring function app exists..."
try {
    az functionapp show --name $FunctionAppName --resource-group $ResourceGroup --output none 2>$null
    Write-Success "Function app already exists."
}
catch {
    Write-Status "Creating function app: $FunctionAppName"
    az functionapp create `
        --name $FunctionAppName `
        --resource-group $ResourceGroup `
        --storage-account $StorageAccount `
        --runtime dotnet-isolated `
        --runtime-version 8 `
        --functions-version 4 `
        --os-type Linux `
        --output none
    Write-Success "Function app created."
}

# Update app settings from local.settings.json
Write-Status "Updating function app settings from local.settings.json..."

$localSettings = Get-Content "local.settings.json" | ConvertFrom-Json
$settingsToUpdate = @()

foreach ($setting in $localSettings.Values.PSObject.Properties) {
    if ($setting.Name -ne "AzureWebJobsStorage" -and $setting.Name -ne "FUNCTIONS_WORKER_RUNTIME") {
        $settingsToUpdate += "$($setting.Name)=$($setting.Value)"
    }
}

if ($settingsToUpdate.Count -gt 0) {
    Write-Status "Applying $($settingsToUpdate.Count) settings to function app..."
    az functionapp config appsettings set `
        --name $FunctionAppName `
        --resource-group $ResourceGroup `
        --settings $settingsToUpdate `
        --output none
    Write-Success "Function app settings updated."
} else {
    Write-Warning "No additional settings found in local.settings.json to apply."
}

# Build the project
Write-Status "Building the project..."
dotnet build --configuration Release --verbosity quiet
if ($LASTEXITCODE -ne 0) {
    Write-Error "Build failed."
    exit 1
}
Write-Success "Project built successfully."

# Deploy to Azure Functions
Write-Status "Deploying to Azure Functions..."
func azure functionapp publish $FunctionAppName --dotnet-isolated

if ($LASTEXITCODE -ne 0) {
    Write-Error "Deployment failed."
    exit 1
}

Write-Success "Deployment completed successfully!"

# Get function app URL
$functionUrl = az functionapp show --name $FunctionAppName --resource-group $ResourceGroup --query defaultHostName -o tsv
Write-Success "Function app is available at: https://$functionUrl"

# Show function URLs
Write-Status "Available endpoints:"
Write-Host "  Health Check: https://$functionUrl/api/health"
Write-Host "  Upload:       https://$functionUrl/api/upload"
Write-Host "  Inference:    https://$functionUrl/api/inference"
Write-Host "  Documents:    https://$functionUrl/api/documents"

Write-Success "🎉 Deployment script completed successfully!"
Write-Status "Next steps:"
Write-Host "  1. Test the health endpoint: Invoke-RestMethod https://$functionUrl/api/health"
Write-Host "  2. Upload a document using the upload endpoint"
Write-Host "  3. Test inference with your documents"