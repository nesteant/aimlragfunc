#!/bin/bash

# Azure Function App Deployment Script
# This script deploys the .NET Azure Function and updates app settings from local.settings.json

set -e  # Exit on any error

# Load environment variables from .env file if it exists
if [ -f ".env" ]; then
    export $(cat .env | grep -v '^#' | xargs)
else
    echo "Warning: .env file not found. Using defaults or command line arguments."
fi

# Configuration variables (with defaults from .env or fallbacks)
RESOURCE_GROUP="${RESOURCE_GROUP:-your-resource-group}"
FUNCTION_APP_NAME="${FUNCTION_APP_NAME:-your-function-app-name}"
STORAGE_ACCOUNT="${STORAGE_ACCOUNT:-your-storage-account}"
LOCATION="${LOCATION:-eastus}"
PROJECT_PATH="."

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m' # No Color

# Function to print colored output
print_status() {
    echo -e "${BLUE}[INFO]${NC} $1"
}

print_success() {
    echo -e "${GREEN}[SUCCESS]${NC} $1"
}

print_warning() {
    echo -e "${YELLOW}[WARNING]${NC} $1"
}

print_error() {
    echo -e "${RED}[ERROR]${NC} $1"
}

# Function to check if command exists
command_exists() {
    command -v "$1" >/dev/null 2>&1
}

# Check prerequisites
print_status "Checking prerequisites..."

if ! command_exists az; then
    print_error "Azure CLI is not installed. Please install it first."
    exit 1
fi

if ! command_exists dotnet; then
    print_error ".NET SDK is not installed. Please install it first."
    exit 1
fi

if ! command_exists func; then
    print_error "Azure Functions Core Tools is not installed. Please install it first."
    exit 1
fi

if [ ! -f "local.settings.json" ]; then
    print_error "local.settings.json file not found in current directory."
    exit 1
fi

print_success "All prerequisites met."

# Login check
print_status "Checking Azure CLI login status..."
if ! az account show > /dev/null 2>&1; then
    print_warning "Not logged in to Azure CLI. Please login."
    az login
fi

print_success "Azure CLI login verified."

# Get current subscription
SUBSCRIPTION_ID=$(az account show --query id -o tsv)
print_status "Using subscription: $SUBSCRIPTION_ID"

# Parse command line arguments
while [[ $# -gt 0 ]]; do
    case $1 in
        -g|--resource-group)
            RESOURCE_GROUP="$2"
            shift 2
            ;;
        -n|--function-app-name)
            FUNCTION_APP_NAME="$2"
            shift 2
            ;;
        -s|--storage-account)
            STORAGE_ACCOUNT="$2"
            shift 2
            ;;
        -l|--location)
            LOCATION="$2"
            shift 2
            ;;
        -h|--help)
            echo "Usage: $0 [OPTIONS]"
            echo "Options:"
            echo "  -g, --resource-group     Resource group name"
            echo "  -n, --function-app-name  Function app name"
            echo "  -s, --storage-account    Storage account name"
            echo "  -l, --location           Azure region (default: eastus)"
            echo "  -h, --help              Show this help message"
            exit 0
            ;;
        *)
            print_error "Unknown option $1"
            exit 1
            ;;
    esac
done

# Validate required parameters
if [ "$RESOURCE_GROUP" = "your-resource-group" ] || [ "$FUNCTION_APP_NAME" = "your-function-app-name" ] || [ "$STORAGE_ACCOUNT" = "your-storage-account" ]; then
    print_error "Please set the required parameters:"
    echo "  Resource Group: $RESOURCE_GROUP"
    echo "  Function App Name: $FUNCTION_APP_NAME"
    echo "  Storage Account: $STORAGE_ACCOUNT"
    echo ""
    echo "Use: $0 -g <resource-group> -n <function-app-name> -s <storage-account>"
    exit 1
fi

print_status "Deployment configuration:"
echo "  Resource Group: $RESOURCE_GROUP"
echo "  Function App Name: $FUNCTION_APP_NAME"
echo "  Storage Account: $STORAGE_ACCOUNT"
echo "  Location: $LOCATION"

# Create resource group if it doesn't exist
print_status "Ensuring resource group exists..."
if ! az group show --name "$RESOURCE_GROUP" > /dev/null 2>&1; then
    print_status "Creating resource group: $RESOURCE_GROUP"
    az group create --name "$RESOURCE_GROUP" --location "$LOCATION"
    print_success "Resource group created."
else
    print_success "Resource group already exists."
fi

# Create storage account if it doesn't exist
print_status "Ensuring storage account exists..."
if ! az storage account show --name "$STORAGE_ACCOUNT" --resource-group "$RESOURCE_GROUP" > /dev/null 2>&1; then
    print_status "Creating storage account: $STORAGE_ACCOUNT"
    az storage account create \
        --name "$STORAGE_ACCOUNT" \
        --resource-group "$RESOURCE_GROUP" \
        --location "$LOCATION" \
        --sku Standard_LRS \
        --kind StorageV2
    print_success "Storage account created."
else
    print_success "Storage account already exists."
fi

# Verify function app exists
print_status "Verifying function app exists..."
if ! az functionapp show --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" > /dev/null 2>&1; then
    print_error "Function app '$FUNCTION_APP_NAME' not found in resource group '$RESOURCE_GROUP'"
    print_error "Please ensure the function app exists before running this script."
    exit 1
else
    print_success "Function app found."
fi

# Extract settings from local.settings.json and update function app settings
print_status "Updating function app settings from local.settings.json..."

# Read local.settings.json and extract Values section
SETTINGS=$(cat local.settings.json | jq -r '.Values | to_entries[] | "\(.key)=\(.value)"' | grep -v "AzureWebJobsStorage" | grep -v "FUNCTIONS_WORKER_RUNTIME")

# Convert settings to space-separated key=value pairs for Azure CLI
SETTINGS_ARRAY=()
while IFS= read -r line; do
    if [ ! -z "$line" ]; then
        SETTINGS_ARRAY+=("$line")
    fi
done <<< "$SETTINGS"

if [ ${#SETTINGS_ARRAY[@]} -gt 0 ]; then
    print_status "Applying ${#SETTINGS_ARRAY[@]} settings to function app..."
    az functionapp config appsettings set \
        --name "$FUNCTION_APP_NAME" \
        --resource-group "$RESOURCE_GROUP" \
        --settings "${SETTINGS_ARRAY[@]}"
    print_success "Function app settings updated."
else
    print_warning "No additional settings found in local.settings.json to apply."
fi

# Clean previous builds to avoid multiple project issues
print_status "Cleaning previous builds..."
rm -rf ./bin ./obj
dotnet clean --configuration Release

# Build the project
print_status "Building the project..."
dotnet build AzureRagFunction.csproj --configuration Release
print_success "Project built successfully."

# Publish the project to a specific folder
print_status "Publishing the project..."
dotnet publish AzureRagFunction.csproj --configuration Release --output ./publish
print_success "Project published successfully."

# Deploy to Azure Functions from the publish folder
print_status "Deploying to Azure Functions..."
cd ./publish
func azure functionapp publish "$FUNCTION_APP_NAME" --dotnet-isolated
cd ..

# Clean up
print_status "Cleaning up temporary files..."
rm -rf ./publish

print_success "Deployment completed successfully!"

# Get function app URL
FUNCTION_URL=$(az functionapp show --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" --query defaultHostName -o tsv)
print_success "Function app is available at: https://$FUNCTION_URL"

# Show function URLs
print_status "Available endpoints:"
echo "  Health Check: https://$FUNCTION_URL/api/health"
echo "  Upload:       https://$FUNCTION_URL/api/upload"
echo "  Inference:    https://$FUNCTION_URL/api/inference"
echo "  Documents:    https://$FUNCTION_URL/api/documents"

# Clean up
print_status "Cleaning up temporary files..."
rm -rf ./publish
print_success "Cleanup completed."

print_success "🎉 Deployment script completed successfully!"
print_status "Next steps:"
echo "  1. Test the health endpoint: curl https://$FUNCTION_URL/api/health"
echo "  2. Upload a document using the upload endpoint"
echo "  3. Test inference with your documents"