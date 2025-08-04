# Azure RAG Function (.NET)

This is a .NET 8 Azure Function implementation of a RAG (Retrieval-Augmented Generation) system using Microsoft Semantic Kernel, converted from the original Python version.

## Features

- **Document Upload**: Upload PDF documents that are processed and stored in Cosmos DB with vector embeddings
- **RAG Inference**: Ask questions and get answers based on uploaded documents using semantic search
- **Document Management**: List and manage uploaded documents
- **Health Check**: Monitor function health status

## Architecture

- **Azure Functions**: Serverless compute platform
- **Semantic Kernel**: Microsoft's SDK for AI orchestration
- **Azure OpenAI**: For chat completion and text embeddings
- **Cosmos DB**: Vector database for storing documents and embeddings
- **Azure Blob Storage**: For storing original PDF files

## API Endpoints

- `POST /api/inference` - Ask questions based on uploaded documents
- `POST /api/upload` - Upload and process PDF documents
- `GET /api/documents` - List all uploaded documents
- `GET /api/health` - Health check endpoint

## Configuration

Configure the following environment variables in `local.settings.json`:

```json
{
  "Values": {
    "AZURE_OPENAI_ENDPOINT": "your-azure-openai-endpoint",
    "AZURE_OPENAI_API_KEY": "your-azure-openai-api-key",
    "AZURE_OPENAI_DEPLOYMENT_NAME": "your-chat-deployment-name",
    "AZURE_OPENAI_EMBEDDING_DEPLOYMENT_NAME": "your-embedding-deployment-name",
    "AZURE_OPENAI_API_VERSION": "2024-02-01",
    "COSMOS_CONNECTION_STRING": "your-cosmos-db-connection-string",
    "COSMOS_DATABASE_NAME": "rag-database",
    "COSMOS_CONTAINER_NAME": "documents",
    "AZURE_STORAGE_CONNECTION_STRING": "your-storage-connection-string",
    "STORAGE_CONTAINER_NAME": "uploaded-documents"
  }
}
```

## Local Development

1. Install .NET 8 SDK
2. Install Azure Functions Core Tools
3. Configure environment variables in `local.settings.json`
4. Run the function locally:

```bash
func start
```

## Dependencies

- Microsoft.SemanticKernel
- Microsoft.Azure.Cosmos
- Azure.Storage.Blobs
- PdfPig (for PDF processing)
- Azure Functions Worker

## Differences from Python Version

- Uses Semantic Kernel instead of LangChain
- Uses PdfPig instead of PyMuPDF for PDF processing
- Native .NET async/await patterns
- Built-in dependency injection
- Strongly typed models and responses