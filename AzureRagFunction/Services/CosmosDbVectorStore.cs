using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using AzureRagFunction.Models;

namespace AzureRagFunction.Services;

public class CosmosDbVectorStore : ICosmosDbVectorStore
{
    private readonly CosmosClient _cosmosClient;
    private readonly Database _database;
    private readonly Container _container;
    private readonly ILogger<CosmosDbVectorStore> _logger;

    public CosmosDbVectorStore(ILogger<CosmosDbVectorStore> logger)
    {
        _logger = logger;
        
        var connectionString = Environment.GetEnvironmentVariable("COSMOS_CONNECTION_STRING") 
            ?? throw new InvalidOperationException("COSMOS_CONNECTION_STRING is not configured");
        var databaseName = Environment.GetEnvironmentVariable("COSMOS_DATABASE_NAME") ?? "rag-database";
        var containerName = Environment.GetEnvironmentVariable("COSMOS_CONTAINER_NAME") ?? "documents";

        _cosmosClient = new CosmosClient(connectionString);
        _database = _cosmosClient.GetDatabase(databaseName);
        _container = _database.GetContainer(containerName);

        InitializeDatabase(databaseName, containerName);
    }

    private void InitializeDatabase(string databaseName, string containerName)
    {
        try
        {
            _cosmosClient.CreateDatabaseIfNotExistsAsync(databaseName).Wait();
            
            var containerProperties = new ContainerProperties(containerName, "/id");
            _database.CreateContainerIfNotExistsAsync(containerProperties).Wait();
            _logger.LogInformation("Initialized Cosmos DB container: {ContainerName}", containerName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing Cosmos DB");
            throw;
        }
    }

    public async Task<string> AddDocumentAsync(Document document)
    {
        try
        {
            var response = await _container.CreateItemAsync(document, new PartitionKey(document.Id));
            return response.Resource.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding document");
            throw;
        }
    }

    public async Task<List<SearchResult>> SearchSimilarDocumentsAsync(float[] embedding, int limit = 5)
    {
        // For now, we'll retrieve all documents and compute similarity in memory
        // In production, you'd want to use proper vector search capabilities
        var query = "SELECT c.id, c.content, c.metadata, c.filename, c.embedding FROM c";
        var queryDefinition = new QueryDefinition(query);

        try
        {
            var queryIterator = _container.GetItemQueryIterator<Document>(queryDefinition);
            var allDocuments = new List<Document>();

            while (queryIterator.HasMoreResults)
            {
                var response = await queryIterator.ReadNextAsync();
                allDocuments.AddRange(response);
            }

            // Calculate cosine similarity in memory
            var results = allDocuments
                .Select(doc => new SearchResult
                {
                    Id = doc.Id,
                    Content = doc.Content,
                    Metadata = doc.Metadata,
                    Filename = doc.Filename,
                    Similarity = CalculateCosineSimilarity(embedding, doc.Vector)
                })
                .OrderByDescending(r => r.Similarity)
                .Take(limit)
                .ToList();

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching documents");
            return new List<SearchResult>();
        }
    }

    private static double CalculateCosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length) return 0;

        var dotProduct = 0.0;
        var normA = 0.0;
        var normB = 0.0;

        for (int i = 0; i < a.Length; i++)
        {
            dotProduct += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return dotProduct / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }

    public async Task<List<Document>> GetAllDocumentsAsync()
    {
        var query = "SELECT c.id, c.filename, c.metadata, c.upload_date FROM c";
        var queryDefinition = new QueryDefinition(query);

        try
        {
            var queryIterator = _container.GetItemQueryIterator<Document>(queryDefinition);
            var results = new List<Document>();

            while (queryIterator.HasMoreResults)
            {
                var response = await queryIterator.ReadNextAsync();
                results.AddRange(response);
            }

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting documents");
            return new List<Document>();
        }
    }

    public async Task<bool> DeleteDocumentAsync(string documentId)
    {
        try
        {
            await _container.DeleteItemAsync<Document>(documentId, new PartitionKey(documentId));
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting document");
            return false;
        }
    }
}