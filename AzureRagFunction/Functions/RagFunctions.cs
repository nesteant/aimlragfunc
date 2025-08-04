using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using AzureRagFunction.Models;
using AzureRagFunction.Services;
using System.Net;
using System.Text.Json;
using System.Text;

namespace AzureRagFunction.Functions;

public class RagFunctions(
    IRagAgent ragAgent,
    ICosmosDbVectorStore vectorStore,
    IDocumentProcessor documentProcessor,
    ILogger<RagFunctions> logger)
{
    [Function("inference")]
    public async Task<HttpResponseData> InferenceAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "inference")] HttpRequestData req)
    {
        logger.LogInformation("Inference function processed a request.");

        try
        {
            var requestBody = await new StreamReader(req.Body).ReadToEndAsync();
            var inferenceRequest = JsonSerializer.Deserialize<InferenceRequest>(requestBody);

            if (inferenceRequest?.Query == null || string.IsNullOrWhiteSpace(inferenceRequest.Query))
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = "Query parameter is required" });
                return errorResponse;
            }

            var result = await ragAgent.RunAsync(inferenceRequest.Query);

            var response = req.CreateResponse(result.Success ? HttpStatusCode.OK : HttpStatusCode.InternalServerError);
            await response.WriteAsJsonAsync(result);
            return response;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in inference");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = ex.Message });
            return errorResponse;
        }
    }

    [Function("upload")]
    public async Task<HttpResponseData> UploadDocumentAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "upload")] HttpRequestData req)
    {
        logger.LogInformation("Upload document function processed a request.");

        try
        {
            // Check for multipart/form-data content type
            if (!req.Headers.TryGetValues("Content-Type", out var contentTypeValues) ||
                !contentTypeValues.Any(ct => ct.Contains("multipart/form-data")))
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = "Content-Type must be multipart/form-data" });
                return errorResponse;
            }

            var contentType = contentTypeValues.First();
            var boundary = ExtractBoundary(contentType);
            
            if (string.IsNullOrEmpty(boundary))
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = "Invalid multipart boundary" });
                return errorResponse;
            }

            // Parse multipart form data
            var (fileContent, filename) = await ParseMultipartAsync(req.Body, boundary);
            
            if (fileContent == null || string.IsNullOrEmpty(filename))
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = "No file uploaded or invalid file" });
                return errorResponse;
            }

            if (!filename.ToLower().EndsWith(".pdf"))
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = "Only PDF files are supported" });
                return errorResponse;
            }

            var documents = await documentProcessor.ProcessPdfAsync(fileContent, filename);

            var documentIds = new List<string>();
            foreach (var doc in documents)
            {
                var docId = await vectorStore.AddDocumentAsync(doc);
                documentIds.Add(docId);
            }

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new UploadResponse
            {
                Success = true,
                Filename = filename,
                ChunksCreated = documents.Count,
                DocumentIds = documentIds
            });
            return response;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in upload");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = ex.Message });
            return errorResponse;
        }
    }

    private static string ExtractBoundary(string contentType)
    {
        var elements = contentType.Split(';');
        var boundaryElement = elements.FirstOrDefault(e => e.Trim().StartsWith("boundary="));
        return boundaryElement?.Split('=')[1].Trim('"') ?? string.Empty;
    }

    private static async Task<(byte[]? fileContent, string? filename)> ParseMultipartAsync(Stream body, string boundary)
    {
        // Read the entire stream as bytes to preserve binary data
        using var memoryStream = new MemoryStream();
        await body.CopyToAsync(memoryStream);
        var allBytes = memoryStream.ToArray();
        
        var boundaryBytes = Encoding.UTF8.GetBytes("--" + boundary);
        var parts = SplitBytesByBoundary(allBytes, boundaryBytes);
        
        foreach (var part in parts)
        {
            if (part.Length == 0) continue;
            
            // Convert part to string to find headers
            var partString = Encoding.UTF8.GetString(part);
            var headerEnd = partString.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            
            if (headerEnd == -1)
                headerEnd = partString.IndexOf("\n\n", StringComparison.Ordinal);
            
            if (headerEnd == -1) continue;

            var headers = partString.Substring(0, headerEnd);
            var contentDisposition = headers.Split('\n')
                .FirstOrDefault(h => h.StartsWith("Content-Disposition:", StringComparison.OrdinalIgnoreCase));
            
            if (contentDisposition == null) continue;

            var filename = ExtractFilename(contentDisposition);
            if (string.IsNullOrEmpty(filename)) continue;

            // Calculate the start of file content in bytes
            var headerBytes = Encoding.UTF8.GetBytes(partString.Substring(0, headerEnd));
            var separatorBytes = partString.Contains("\r\n\r\n") ? 
                Encoding.UTF8.GetBytes("\r\n\r\n") : 
                Encoding.UTF8.GetBytes("\n\n");
            
            var contentStart = headerBytes.Length + separatorBytes.Length;
            var contentLength = part.Length - contentStart;
            
            if (contentLength <= 0) continue;
            
            var fileContent = new byte[contentLength];
            Array.Copy(part, contentStart, fileContent, 0, contentLength);
            
            // Remove trailing boundary if present
            fileContent = RemoveTrailingBoundary(fileContent);
            
            return (fileContent, filename);
        }

        return (null, null);
    }

    private static List<byte[]> SplitBytesByBoundary(byte[] data, byte[] boundary)
    {
        var parts = new List<byte[]>();
        var startIndex = 0;
        
        while (startIndex < data.Length)
        {
            var boundaryIndex = FindBytesIndex(data, boundary, startIndex);
            if (boundaryIndex == -1)
            {
                // Add remaining data if any
                if (startIndex < data.Length)
                {
                    var remainingLength = data.Length - startIndex;
                    var remaining = new byte[remainingLength];
                    Array.Copy(data, startIndex, remaining, 0, remainingLength);
                    parts.Add(remaining);
                }
                break;
            }
            
            if (boundaryIndex > startIndex)
            {
                var partLength = boundaryIndex - startIndex;
                var part = new byte[partLength];
                Array.Copy(data, startIndex, part, 0, partLength);
                parts.Add(part);
            }
            
            startIndex = boundaryIndex + boundary.Length;
        }
        
        return parts;
    }
    
    private static int FindBytesIndex(byte[] source, byte[] pattern, int startIndex)
    {
        for (int i = startIndex; i <= source.Length - pattern.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < pattern.Length; j++)
            {
                if (source[i + j] != pattern[j])
                {
                    match = false;
                    break;
                }
            }
            if (match) return i;
        }
        return -1;
    }
    
    private static byte[] RemoveTrailingBoundary(byte[] content)
    {
        // Remove trailing \r\n-- or \n-- if present
        var endIndex = content.Length;
        
        // Look for trailing boundary markers
        while (endIndex > 0 && (content[endIndex - 1] == '-' || content[endIndex - 1] == '\r' || content[endIndex - 1] == '\n'))
        {
            endIndex--;
        }
        
        if (endIndex < content.Length)
        {
            var trimmed = new byte[endIndex];
            Array.Copy(content, 0, trimmed, 0, endIndex);
            return trimmed;
        }
        
        return content;
    }

    private static string ExtractFilename(string contentDisposition)
    {
        var parts = contentDisposition.Split(';');
        var filenamePart = parts.FirstOrDefault(p => p.Trim().StartsWith("filename="));
        
        if (filenamePart == null) return string.Empty;
        
        var filename = filenamePart.Split('=')[1].Trim().Trim('"');
        return Path.GetFileName(filename); // Extract just the filename without path
    }

    [Function("documents")]
    public async Task<HttpResponseData> ListDocumentsAsync(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents")] HttpRequestData req)
    {
        logger.LogInformation("List documents function processed a request.");

        try
        {
            var documents = await vectorStore.GetAllDocumentsAsync();

            var uniqueFiles = documents
                .GroupBy(doc => doc.Filename)
                .Select(group => new DocumentSummary
                {
                    Filename = group.Key,
                    UploadDate = group.First().UploadDate,
                    DocumentCount = group.Count()
                })
                .ToList();

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new DocumentsResponse
            {
                Success = true,
                Files = uniqueFiles,
                TotalDocuments = documents.Count
            });
            return response;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in list documents");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new ErrorResponse { Error = ex.Message });
            return errorResponse;
        }
    }
}