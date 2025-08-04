using AzureRagFunction.Models;

namespace AzureRagFunction.Services;

public interface IDocumentProcessor
{
    Task<List<Document>> ProcessPdfAsync(byte[] fileContent, string filename);
    Task<float[]> CreateEmbeddingsAsync(string text);
}