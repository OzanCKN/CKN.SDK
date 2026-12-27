using System.Net;
using System.Text;
using CKN.Sdk.AI;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace CKN.Sdk.Tests.AI;

/// <summary>
/// The Semantic Kernel core and its connectors come from separately versioned packages. A wrong pairing still compiles
/// and only fails when a connector is used, so these tests resolve every connector and complete one call.
/// </summary>
public class SemanticKernelPackagePairingTests
{
    public static TheoryData<string, string?> Providers => new()
    {
        { "local", null },
        { "gemini", null },
        { "azure", "https://ckn.openai.azure.com/" },
        { "openai", null }
    };

    [Theory]
    [MemberData(nameof(Providers))]
    public void AddCKNSemanticKernel_ResolvesTheChatService(string provider, string? azureEndpoint)
    {
        using var services = Build(new Dictionary<string, string?>
        {
            ["FeatureManagement:UseLocalLLM"] = (provider == "local").ToString(),
            ["FeatureManagement:UseCloudLLM"] = (provider == "gemini").ToString(),
            ["CloudLLM:Provider"] = "Gemini",
            ["AzureOpenAI:Endpoint"] = azureEndpoint,
            ["AzureOpenAI:ApiKey"] = "test",
            ["AzureOpenAI:EmbeddingDeploymentName"] = "embed"
        });

        services.GetRequiredService<Kernel>().GetRequiredService<IChatCompletionService>().Should().NotBeNull();
    }

    [Fact]
    public async Task LocalModel_AnswersAChatCall()
    {
        const string Response = """
            {"id":"1","object":"chat.completion","created":1800000000,"model":"llama3","choices":[{"index":0,"message":{"role":"assistant","content":"merhaba"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}
            """;
        using var server = new HttpListener();
        var endpoint = StartOnFreePort(server);
        var serving = Task.Run(async () =>
        {
            var context = await server.GetContextAsync();
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(Response));
            context.Response.Close();
        });
        using var services = Build(new Dictionary<string, string?> { ["Ollama:Endpoint"] = endpoint + "v1" });

        var chat = services.GetRequiredService<Kernel>().GetRequiredService<IChatCompletionService>();
        var answer = await chat.GetChatMessageContentAsync("selam");
        await serving;

        answer.Content.Should().Be("merhaba");
    }

    [Fact]
    public void AddCknGemini_ResolvesTheChatClient()
    {
        using var services = new ServiceCollection().AddCknGemini(options => options.ApiKey = "test").BuildServiceProvider();

        services.GetRequiredService<IChatClient>().Should().NotBeNull();
    }

    private static ServiceProvider Build(Dictionary<string, string?> settings) => new ServiceCollection()
        .AddLogging()
        .AddCKNSemanticKernel(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
        .BuildServiceProvider();

    private static string StartOnFreePort(HttpListener server)
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var endpoint = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        probe.Stop();
        server.Prefixes.Add(endpoint);
        server.Start();
        return endpoint;
    }
}
