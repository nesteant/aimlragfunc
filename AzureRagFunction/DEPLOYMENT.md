# Azure Function Deployment Guide

This guide covers deploying the Azure RAG Function to Azure using the provided deployment scripts.

## Prerequisites

Before deploying, ensure you have the following installed:

1. **Azure CLI** - [Install Azure CLI](https://docs.microsoft.com/en-us/cli/azure/install-azure-cli)
2. **.NET 9 SDK** - [Install .NET](https://dotnet.microsoft.com/download)
3. **Azure Functions Core Tools** - [Install Functions Core Tools](https://docs.microsoft.com/en-us/azure/azure-functions/functions-run-local)
4. **jq** (for bash scripts) - `brew install jq` (macOS) or equivalent

## Configuration

### 1. Update deploy-config.json

Edit `deploy-config.json` with your Azure resource names:

```json
{
  "resourceGroup": "rg-rag-function",
  "functionAppName": "func-rag-ai-app-unique",
  "storageAccount": "stragfunction123unique",
  "location": "eastus",
  "runtime": "dotnet-isolated",
  "runtimeVersion": "8",
  "functionsVersion": "4",
  "osType": "Linux"
}
```

**Important:** Storage account names must be:
- 3-24 characters long
- Lowercase letters and numbers only
- Globally unique across all Azure

### 2. Configure local.settings.json

Ensure your `local.settings.json` contains all required settings:

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
    "AZURE_OPENAI_ENDPOINT": "your-azure-openai-endpoint",
    "AZURE_OPENAI_API_KEY": "your-api-key",
    "AZURE_OPENAI_DEPLOYMENT_NAME": "gpt-4o-mini",
    "AZURE_OPENAI_EMBEDDING_DEPLOYMENT_NAME": "text-embedding-3-small",
    "AZURE_OPENAI_API_VERSION": "2024-07-18",
    "COSMOS_CONNECTION_STRING": "your-cosmos-connection-string",
    "COSMOS_DATABASE_NAME": "rag-database",
    "COSMOS_CONTAINER_NAME": "documents",
    "AZURE_STORAGE_CONNECTION_STRING": "your-storage-connection-string",
    "STORAGE_CONTAINER_NAME": "uploaded-documents"
  }
}
```

## Deployment Options

### Option 1: Quick Deployment (Recommended)

For regular deployments after initial setup:

**Linux/macOS:**
```bash
./quick-deploy.sh
```

**Windows PowerShell:**
```powershell
.\deploy.ps1
```

### Option 2: Full Deployment Script

For initial deployment or when you need to create resources:

**Linux/macOS:**
```bash
./deploy.sh -g "rg-rag-function" -n "func-rag-ai-app" -s "stragfunction123"
```

**Windows PowerShell:**
```powershell
.\deploy.ps1 -ResourceGroup "rg-rag-function" -FunctionAppName "func-rag-ai-app" -StorageAccount "stragfunction123"
```

### Option 3: Manual Deployment

If you prefer manual control:

```bash
# 1. Login to Azure
az login

# 2. Build the project
dotnet build --configuration Release

# 3. Update app settings
az functionapp config appsettings set \
  --name "your-function-app" \
  --resource-group "your-resource-group" \
  --settings AZURE_OPENAI_ENDPOINT="your-endpoint" \
             AZURE_OPENAI_API_KEY="your-key"
             # ... other settings

# 4. Deploy
func azure functionapp publish "your-function-app" --dotnet-isolated
```

## What the Scripts Do

### Full Deployment Script (`deploy.sh` / `deploy.ps1`)
1. ✅ Checks prerequisites (Azure CLI, .NET SDK, Functions Core Tools)
2. ✅ Verifies Azure CLI login
3. ✅ Creates resource group (if not exists)
4. ✅ Creates storage account (if not exists)
5. ✅ Creates function app (if not exists)
6. ✅ Extracts settings from `local.settings.json`
7. ✅ Updates Azure Function app settings
8. ✅ Builds the project
9. ✅ Publishes to Azure
10. ✅ Displays deployment results and endpoints

### Quick Deployment Script (`quick-deploy.sh`)
1. ✅ Reads configuration from `deploy-config.json`
2. ✅ Updates app settings from `local.settings.json`
3. ✅ Builds and deploys the function
4. ✅ Shows deployment results

## After Deployment

### Test Your Deployment

1. **Health Check:**
   ```bash
   curl https://your-function-app.azurewebsites.net/api/health
   ```

2. **Upload a Document:**
   ```bash
   curl -X POST https://your-function-app.azurewebsites.net/api/upload \
     --form 'file=@"/path/to/your/document.pdf"'
   ```

3. **List Documents:**
   ```bash
   curl https://your-function-app.azurewebsites.net/api/documents
   ```

4. **Test Inference:**
   ```bash
   curl -X POST https://your-function-app.azurewebsites.net/api/inference \
     -H "Content-Type: application/json" \
     -d '{"query": "What information is in the uploaded documents?"}'
   ```

### Monitor Your Function

- **Azure Portal:** Navigate to your Function App to monitor logs and metrics
- **Application Insights:** View detailed telemetry and performance data
- **Log Stream:** Use `func azure functionapp logstream <function-app-name>` for real-time logs

## Troubleshooting

### Common Issues

1. **"Storage account name already exists"**
   - Storage account names must be globally unique
   - Try adding numbers or your initials to make it unique

2. **"Function app name already exists"**
   - Function app names must be globally unique
   - Try adding a suffix like `-dev` or `-prod`

3. **"Deployment failed"**
   - Check that all required settings are in `local.settings.json`
   - Verify Azure OpenAI and Cosmos DB credentials are correct
   - Ensure you have proper permissions in the Azure subscription

4. **"Function not responding"**
   - Check Application Insights for errors
   - Verify environment variables are set correctly in Azure
   - Check that the function app is running (not stopped)

### Getting Help

- View logs: `func azure functionapp logstream <function-app-name>`
- Check Azure Portal for detailed error messages
- Verify all environment variables are correctly set

## Security Notes

- ⚠️ Never commit `local.settings.json` with real credentials to version control
- ✅ Use Azure Key Vault for production deployments
- ✅ Enable authentication on your function app for production use
- ✅ Consider using managed identities instead of connection strings