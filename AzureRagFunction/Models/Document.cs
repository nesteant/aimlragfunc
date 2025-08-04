using Newtonsoft.Json;

namespace AzureRagFunction.Models;

public class Document
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("filename")]
    public string Filename { get; set; } = string.Empty;

    [JsonProperty("content")]
    public string Content { get; set; } = string.Empty;

    [JsonProperty("chunk_index")]
    public int ChunkIndex { get; set; }

    [JsonProperty("total_chunks")]
    public int TotalChunks { get; set; }

    [JsonProperty("vector")]
    public float[] Vector { get; set; } = Array.Empty<float>();

    [JsonProperty("metadata")]
    public DocumentMetadata Metadata { get; set; } = new();

    [JsonProperty("upload_date")]
    public string UploadDate { get; set; } = string.Empty;
}

public class DocumentMetadata
{
    [JsonProperty("source")]
    public string Source { get; set; } = string.Empty;

    [JsonProperty("chunk")]
    public int Chunk { get; set; }

    [JsonProperty("total_chunks")]
    public int TotalChunks { get; set; }
}

public class DocumentSummary
{
    [JsonProperty("filename")]
    public string Filename { get; set; } = string.Empty;

    [JsonProperty("upload_date")]
    public string? UploadDate { get; set; }

    [JsonProperty("document_count")]
    public int DocumentCount { get; set; }
}

public class SearchResult
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("content")]
    public string Content { get; set; } = string.Empty;

    [JsonProperty("metadata")]
    public DocumentMetadata Metadata { get; set; } = new();

    [JsonProperty("filename")]
    public string Filename { get; set; } = string.Empty;

    [JsonProperty("similarity")]
    public double Similarity { get; set; }
}