using Azure.Storage.Blobs;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel.Embeddings;
using AzureRagFunction.Models;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using System.Text;

#pragma warning disable SKEXP0001

namespace AzureRagFunction.Services;

public class DocumentProcessor : IDocumentProcessor
{
    private readonly ITextEmbeddingGenerationService _embeddingService;
    private readonly BlobServiceClient? _blobServiceClient;
    private readonly string _containerName;
    private readonly ILogger<DocumentProcessor> _logger;

    public DocumentProcessor(ITextEmbeddingGenerationService embeddingService, ILogger<DocumentProcessor> logger)
    {
        _embeddingService = embeddingService;
        _logger = logger;
        _containerName = Environment.GetEnvironmentVariable("STORAGE_CONTAINER_NAME") ?? "uploaded-documents";

        var storageConnectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING");
        if (!string.IsNullOrEmpty(storageConnectionString))
        {
            _blobServiceClient = new BlobServiceClient(storageConnectionString);
            EnsureContainerExists();
        }
        else
        {
            _logger.LogWarning("Azure Storage not configured. File storage disabled.");
        }
    }

    private void EnsureContainerExists()
    {
        try
        {
            if (_blobServiceClient != null)
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(_containerName);
                containerClient.CreateIfNotExists();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error ensuring container exists");
        }
    }

    public async Task<List<Document>> ProcessPdfAsync(byte[] fileContent, string filename)
    {
        try
        {
            var fullText = ExtractTextFromPdf(fileContent);
            var chunks = SplitText(fullText);
            var documents = new List<Document>();

            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                var chunkEmbedding = await CreateEmbeddingsAsync(chunk);

                var document = new Document
                {
                    Id = Guid.NewGuid().ToString(),
                    Filename = filename,
                    Content = chunk,
                    ChunkIndex = i,
                    TotalChunks = chunks.Count,
                    Vector = chunkEmbedding,
                    Metadata = new DocumentMetadata
                    {
                        Source = filename,
                        Chunk = i,
                        TotalChunks = chunks.Count
                    },
                    UploadDate = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
                };

                documents.Add(document);
            }

            if (_blobServiceClient != null)
            {
                await StoreFileInBlobAsync(fileContent, filename);
            }

            _logger.LogInformation("Processed {Filename} into {ChunkCount} chunks", filename, chunks.Count);
            return documents;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing PDF");
            throw;
        }
    }

    private string ExtractTextFromPdf(byte[] fileContent)
    {
        var fullText = new StringBuilder();

        using var document = PdfDocument.Open(fileContent);
        foreach (Page page in document.GetPages())
        {
            var pageText = page.Text;
            fullText.AppendLine(pageText);
        }

        return fullText.ToString();
    }

    private List<string> SplitText(string text)
    {
        const int chunkSize = 1000;
        const int chunkOverlap = 200;
        
        var chunks = new List<string>();
        var separators = new[] { "\n\n", "\n", " ", "" };

        if (text.Length <= chunkSize)
        {
            chunks.Add(text);
            return chunks;
        }

        var start = 0;
        while (start < text.Length)
        {
            var end = Math.Min(start + chunkSize, text.Length);
            
            if (end < text.Length)
            {
                // Try to find a good break point
                foreach (var separator in separators)
                {
                    var lastIndex = text.LastIndexOf(separator, end, Math.Min(chunkSize / 4, end - start));
                    if (lastIndex > start)
                    {
                        end = lastIndex + separator.Length;
                        break;
                    }
                }
            }

            var chunk = text.Substring(start, end - start).Trim();
            if (!string.IsNullOrEmpty(chunk))
            {
                chunks.Add(chunk);
            }

            start = Math.Max(start + chunkSize - chunkOverlap, end);
        }

        return chunks;
    }

    private async Task StoreFileInBlobAsync(byte[] fileContent, string filename)
    {
        try
        {
            if (_blobServiceClient != null)
            {
                var blobName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{filename}";
                var containerClient = _blobServiceClient.GetBlobContainerClient(_containerName);
                var blobClient = containerClient.GetBlobClient(blobName);
                
                using var stream = new MemoryStream(fileContent);
                await blobClient.UploadAsync(stream, overwrite: true);
                
                _logger.LogInformation("Stored file in blob storage: {BlobName}", blobName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing file in blob");
        }
    }

    public async Task<float[]> CreateEmbeddingsAsync(string text)
    {
        try
        {
            var embedding = await _embeddingService.GenerateEmbeddingAsync(text);
            return embedding.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating embeddings");
            throw;
        }
    }
}