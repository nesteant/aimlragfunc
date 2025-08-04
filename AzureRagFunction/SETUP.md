# Azure RAG Function - Setup Guide

This guide helps you set up your environment for local development and Azure deployment.

## Quick Start

### 1. Copy the example files

```bash
# Copy environment file
cp .env.example .env

# Copy local settings (optional - setup-env.sh will generate this)
cp local.settings.json.example local.settings.json
```

### 2. Edit .env file

Open `.env` in your editor and fill in your actual values:

```bash
# Azure Resources
RESOURCE_GROUP=rg-rag-function
FUNCTION_APP_NAME=func-rag-ai-unique-name
STORAGE_ACCOUNT=stragfunctionunique123
LOCATION=eastus

# Azure OpenAI
AZURE_OPENAI_ENDPOINT=https://your-endpoint.openai.azure.com/
AZURE_OPENAI_API_KEY=your-api-key-here
AZURE_OPENAI_DEPLOYMENT_NAME=gpt-4o-mini
AZURE_OPENAI_EMBEDDING_DEPLOYMENT_NAME=text-embedding-3-small
AZURE_OPENAI_API_VERSION=2024-07-18

# Cosmos DB
COSMOS_CONNECTION_STRING=AccountEndpoint=https://...
COSMOS_DATABASE_NAME=rag-database
COSMOS_CONTAINER_NAME=documents

# Azure Storage
AZURE_STORAGE_CONNECTION_STRING=DefaultEndpointsProtocol=https;...
STORAGE_CONTAINER_NAME=uploaded-documents
```

### 3. Generate configuration files

Run the setup script to generate `local.settings.json` and `deploy-config.json` from your `.env` file:

```bash
./setup-env.sh
```

This will:
- ✅ Generate `local.settings.json` from `.env` values
- ✅ Generate `deploy-config.json` from `.env` values
- ✅ Backup existing files if they exist

### 4. Run locally

```bash
func start
```

### 5. Deploy to Azure

```bash
# First time deployment (creates resources)
./deploy.sh

# Subsequent deployments (faster)
./quick-deploy.sh
```

## Environment Variables

### Required Variables

| Variable | Description | Example |
|----------|-------------|---------|
| `RESOURCE_GROUP` | Azure resource group name | `rg-rag-function` |
| `FUNCTION_APP_NAME` | Function app name (must be unique) | `func-rag-ai-app-dev` |
| `STORAGE_ACCOUNT` | Storage account name (must be unique) | `stragfunction123` |
| `LOCATION` | Azure region | `eastus` |
| `AZURE_OPENAI_ENDPOINT` | Your Azure OpenAI endpoint | `https://xxx.openai.azure.com/` |
| `AZURE_OPENAI_API_KEY` | Azure OpenAI API key | `your-key` |
| `AZURE_OPENAI_DEPLOYMENT_NAME` | Chat model deployment | `gpt-4o-mini` |
| `AZURE_OPENAI_EMBEDDING_DEPLOYMENT_NAME` | Embedding model deployment | `text-embedding-3-small` |
| `COSMOS_CONNECTION_STRING` | Cosmos DB connection string | `AccountEndpoint=...` |
| `AZURE_STORAGE_CONNECTION_STRING` | Storage connection string | `DefaultEndpointsProtocol=...` |

## Security Best Practices

### What NOT to commit

The following files contain sensitive data and should NEVER be committed:

- ❌ `.env` - Contains all your secrets
- ❌ `local.settings.json` - Contains secrets for local development
- ❌ `deploy-config.json` - Contains resource names

### What TO commit

These example files are safe to commit and help others set up:

- ✅ `.env.example` - Template without secrets
- ✅ `local.settings.json.example` - Template without secrets
- ✅ `deploy-config.json.example` - Template for resource names

### Using Azure Key Vault (Production)

For production deployments, consider using Azure Key Vault:

```bash
# Create Key Vault
az keyvault create --name "kv-rag-function" --resource-group $RESOURCE_GROUP

# Add secrets
az keyvault secret set --vault-name "kv-rag-function" --name "OpenAIKey" --value $AZURE_OPENAI_API_KEY

# Grant function app access
az functionapp identity assign --name $FUNCTION_APP_NAME --resource-group $RESOURCE_GROUP
```

Then reference in app settings:
```json
{
  "AZURE_OPENAI_API_KEY": "@Microsoft.KeyVault(SecretUri=https://kv-rag-function.vault.azure.net/secrets/OpenAIKey/)"
}
```

## Troubleshooting

### setup-env.sh issues

**"Permission denied"**
```bash
chmod +x setup-env.sh
```

**".env file not found"**
```bash
cp .env.example .env
# Then edit .env with your values
```

### Deployment issues

**"Storage account name already exists"**
- Storage names must be globally unique
- Add random numbers or your initials

**"Function app name already exists"**
- Function names must be globally unique
- Add a suffix like `-dev` or `-prod`

## Multiple Environments

To manage multiple environments (dev, staging, prod):

```bash
# Create environment-specific files
cp .env.example .env.dev
cp .env.example .env.staging
cp .env.example .env.prod

# Use specific environment
cp .env.dev .env
./setup-env.sh
./deploy.sh
```

## Next Steps

1. ✅ Set up your `.env` file with real values
2. ✅ Run `./setup-env.sh` to generate configs
3. ✅ Test locally with `func start`
4. ✅ Deploy with `./deploy.sh`
5. ✅ Test your endpoints

Remember: Keep your `.env` file secure and never commit it to version control!