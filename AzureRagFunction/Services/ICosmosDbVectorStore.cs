using AzureRagFunction.Models;

namespace AzureRagFunction.Services;

public interface ICosmosDbVectorStore
{
    Task<string> AddDocumentAsync(Document document);
    Task<List<SearchResult>> SearchSimilarDocumentsAsync(float[] embedding, int limit = 5);
    Task<List<Document>> GetAllDocumentsAsync();
    Task<bool> DeleteDocumentAsync(string documentId);
}