#!/bin/bash

# Quick Azure Function Deployment Script
# This script uses deploy-config.json for configuration

set -e

# Colors
GREEN='\033[0;32m'
BLUE='\033[0;34m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
NC='\033[0m'

print_status() { echo -e "${BLUE}[INFO]${NC} $1"; }
print_success() { echo -e "${GREEN}[SUCCESS]${NC} $1"; }
print_warning() { echo -e "${YELLOW}[WARNING]${NC} $1"; }
print_error() { echo -e "${RED}[ERROR]${NC} $1"; }

# Load environment variables from .env file if it exists
if [ -f ".env" ]; then
    export $(cat .env | grep -v '^#' | xargs)
fi

# Check if config file exists, otherwise use env variables
if [ -f "deploy-config.json" ]; then
    # Read configuration from file
    RESOURCE_GROUP=$(jq -r '.resourceGroup' deploy-config.json)
    FUNCTION_APP_NAME=$(jq -r '.functionAppName' deploy-config.json)
    STORAGE_ACCOUNT=$(jq -r '.storageAccount' deploy-config.json)
    LOCATION=$(jq -r '.location' deploy-config.json)
else
    # Use environment variables
    if [ -z "$RESOURCE_GROUP" ] || [ -z "$FUNCTION_APP_NAME" ] || [ -z "$STORAGE_ACCOUNT" ]; then
        print_error "Either deploy-config.json or .env file with required variables must exist."
        print_error "Run ./setup-env.sh to generate configuration files from .env"
        exit 1
    fi
    LOCATION="${LOCATION:-eastus}"
fi

print_status "Quick deployment starting..."
print_status "App: $FUNCTION_APP_NAME"
print_status "Resource Group: $RESOURCE_GROUP"

# Check if logged in
if ! az account show > /dev/null 2>&1; then
    print_warning "Please login to Azure CLI first."
    az login
fi

# Update app settings from local.settings.json
if [ -f "local.settings.json" ]; then
    print_status "Updating app settings..."
    
    # Extract and apply settings
    SETTINGS=$(cat local.settings.json | jq -r '.Values | to_entries[] | select(.key != "AzureWebJobsStorage" and .key != "FUNCTIONS_WORKER_RUNTIME") | "\(.key)=\(.value)"')
    
    if [ ! -z "$SETTINGS" ]; then
        SETTINGS_ARRAY=()
        while IFS= read -r line; do
            if [ ! -z "$line" ]; then
                SETTINGS_ARRAY+=("$line")
            fi
        done <<< "$SETTINGS"
        
        if [ ${#SETTINGS_ARRAY[@]} -gt 0 ]; then
            az functionapp config appsettings set \
                --name "$FUNCTION_APP_NAME" \
                --resource-group "$RESOURCE_GROUP" \
                --settings "${SETTINGS_ARRAY[@]}" \
                --output none
            print_success "App settings updated (${#SETTINGS_ARRAY[@]} settings)"
        fi
    fi
else
    print_warning "local.settings.json not found, skipping app settings update"
fi

# Clean and build
print_status "Cleaning previous builds..."
rm -rf ./bin ./obj
dotnet clean --configuration Release --verbosity quiet

print_status "Building project..."
dotnet build AzureRagFunction.csproj --configuration Release --verbosity quiet

print_status "Publishing project..."
dotnet publish AzureRagFunction.csproj --configuration Release --output ./publish --verbosity quiet

print_status "Deploying to Azure..."
cd ./publish
func azure functionapp publish "$FUNCTION_APP_NAME" --dotnet-isolated
cd ..

print_status "Cleaning up..."
rm -rf ./publish

# Get function URL
FUNCTION_URL=$(az functionapp show --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" --query defaultHostName -o tsv)

print_success "🚀 Deployment completed!"
print_success "Function URL: https://$FUNCTION_URL"
print_status "Test endpoints:"
echo "  curl https://$FUNCTION_URL/api/health"
echo "  curl https://$FUNCTION_URL/api/documents"