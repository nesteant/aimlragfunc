using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.SemanticKernel;
using AzureRagFunction.Services;

#pragma warning disable SKEXP0010

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();
        
        // Add Semantic Kernel with Azure OpenAI
        var kernelBuilder = services.AddKernel();
        kernelBuilder
            .AddAzureOpenAIChatCompletion(
                deploymentName: Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME")!,
                endpoint: Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")!,
                apiKey: Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY")!)
            .AddAzureOpenAITextEmbeddingGeneration(
                deploymentName: Environment.GetEnvironmentVariable("AZURE_OPENAI_EMBEDDING_DEPLOYMENT_NAME")!,
                endpoint: Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")!,
                apiKey: Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY")!);
        
        kernelBuilder.Plugins.AddFromType<RagSearchPlugin>();
        // Register services
        services.AddSingleton<ICosmosDbVectorStore, CosmosDbVectorStore>();
        services.AddSingleton<IDocumentProcessor, DocumentProcessor>();
        services.AddSingleton<IRagAgent, RagAgent>();
    })
    .Build();

host.Run();