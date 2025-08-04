using AzureRagFunction.Models;

namespace AzureRagFunction.Services;

public interface IRagAgent
{
    Task<InferenceResponse> RunAsync(string query);
    void ClearMemory();
}