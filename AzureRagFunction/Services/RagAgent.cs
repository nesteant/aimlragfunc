using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using AzureRagFunction.Models;
using System.ComponentModel;
using System.Text;

namespace AzureRagFunction.Services;

public class RagAgent : IRagAgent
{
    private readonly Kernel _kernel;
    private readonly IChatCompletionService _chatService;
    private readonly ILogger<RagAgent> _logger;
    private readonly ChatHistory _chatHistory;

    public RagAgent(
        Kernel kernel,
        ILogger<RagAgent> logger)
    {
        _kernel = kernel;
        _logger = logger;

        _chatService = _kernel.GetRequiredService<IChatCompletionService>();
        _chatHistory = [];

        const string systemPrompt = @"You are a helpful AI assistant with access to a document knowledge base.
When answering questions:
1. First search the knowledge base using the rag_search function
2. Use the retrieved information to provide accurate answers
3. If no relevant information is found, say so clearly
4. Always cite the source documents when using information from them";

        _chatHistory.AddSystemMessage(systemPrompt);
    }

    public async Task<InferenceResponse> RunAsync(string query)
    {
        try
        {
            _chatHistory.AddUserMessage(query);

            var executionSettings = new AzureOpenAIPromptExecutionSettings
            {
                FunctionChoiceBehavior = FunctionChoiceBehavior.Required()
            };
            var result = await _chatService.GetChatMessageContentAsync(_chatHistory, executionSettings, _kernel);

            _chatHistory.AddAssistantMessage(result.Content ?? string.Empty);

            return new InferenceResponse
            {
                Success = true,
                Response = result.Content,
                Query = query
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running agent");
            return new InferenceResponse
            {
                Success = false,
                Error = ex.Message,
                Query = query
            };
        }
    }

    public void ClearMemory()
    {
        _chatHistory.Clear();
        _chatHistory.AddSystemMessage(
            @"You are a helpful AI assistant with access to a document knowledge base.
When answering questions:
1. First search the knowledge base using the rag_search function
2. Use the retrieved information to provide accurate answers
3. If no relevant information is found, say so clearly
4. Always cite the source documents when using information from them");
    }
}

public class RagSearchPlugin(
    IDocumentProcessor documentProcessor,
    ICosmosDbVectorStore vectorStore,
    ILogger<RagSearchPlugin> logger)
{
    [KernelFunction("rag_search")]
    [Description("Search through uploaded documents using semantic similarity. Returns relevant document chunks.")]
    public async Task<string> SearchAsync(
        [Description("The search query to find relevant documents")]
        string query,
        [Description("Number of top results to return")]
        int topK = 5)
    {
        try
        {
            var queryEmbedding = await documentProcessor.CreateEmbeddingsAsync(query);
            var similarDocs = await vectorStore.SearchSimilarDocumentsAsync(queryEmbedding, topK);

            if (!similarDocs.Any())
            {
                return "No relevant documents found in the knowledge base.";
            }

            var results = new StringBuilder();
            foreach (var doc in similarDocs)
            {
                results.AppendLine($"Source: {doc.Filename}");
                results.AppendLine($"Content: {doc.Content}");
                results.AppendLine($"Similarity: {doc.Similarity:F4}");
                results.AppendLine("---");
            }

            return results.ToString();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in RAG search");
            return $"Error searching documents: {ex.Message}";
        }
    }
}