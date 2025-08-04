using System.Text.Json.Serialization;

namespace AzureRagFunction.Models;

public class InferenceRequest
{
    [JsonPropertyName("query")]
    public string Query { get; set; } = string.Empty;
}

public class InferenceResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("response")]
    public string? Response { get; set; }

    [JsonPropertyName("query")]
    public string Query { get; set; } = string.Empty;

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

public class UploadResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("filename")]
    public string? Filename { get; set; }

    [JsonPropertyName("chunks_created")]
    public int ChunksCreated { get; set; }

    [JsonPropertyName("document_ids")]
    public List<string> DocumentIds { get; set; } = new();

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

public class DocumentsResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("files")]
    public List<DocumentSummary> Files { get; set; } = new();

    [JsonPropertyName("total_documents")]
    public int TotalDocuments { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

public class HealthResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("service")]
    public string Service { get; set; } = string.Empty;
}

public class ErrorResponse
{
    [JsonPropertyName("error")]
    public string Error { get; set; } = string.Empty;
}