using System.ClientModel;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Embeddings;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Tagging;

namespace SCFD.RealEstate.Api.Configurations;

internal static class PostSearchConfiguration
{
    private const string AiEnabledSetting = "Harvest:Processing:Ai:Enabled";
    private const string AnswerModel = PostSearchOptions.SectionName + ":AnswerModel";
    private const string EmbeddingModel = PostSearchOptions.SectionName + ":EmbeddingModel";

    internal static void AddPostSearchModels(this WebApplicationBuilder builder)
    {
        if (builder.Configuration["HarvestSources:Audience"] is "public")
            return;

        builder.Services.AddOptions<PostSearchOptions>().BindConfiguration(PostSearchOptions.SectionName);

        if (string.IsNullOrWhiteSpace(builder.Configuration[EmbeddingModel]))
            return;

        var model = ParseRoute(builder.Configuration[EmbeddingModel]!)
            ?? throw new InvalidOperationException("Harvest:Search:EmbeddingModel must be a provider/model reference.");
        var provider = builder.Configuration.GetSection($"{AiProvidersOptions.SectionName}:{model.Provider}");
        string? key = provider["ApiKey"];
        var kind = provider["Kind"] ?? model.Provider;

        if (kind != "openai" || string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("The search embedding model requires a configured OpenAI-compatible provider.");

        var url = provider["BaseUrl"] ?? "https://api.openai.com/v1";

        if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) || endpoint.UserInfo.Length > 0
            || (endpoint.Scheme != Uri.UriSchemeHttps && !(endpoint.IsLoopback && endpoint.Scheme == Uri.UriSchemeHttp)))
            throw new InvalidOperationException("The embedding endpoint requires HTTPS or loopback HTTP.");

        string endpointHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.AbsoluteUri)));
        builder.Services.TryAddSingleton<IPostSearchEmbeddings>(_ =>
            new OpenAiPostSearchEmbeddings(model, endpointHash, new EmbeddingClient(model.Model, new ApiKeyCredential(key),
                new OpenAIClientOptions { Endpoint = endpoint, NetworkTimeout = TimeSpan.FromSeconds(30) }).AsIEmbeddingGenerator()));
    }

    internal static async Task EnsurePostSearchPromptAsync(this WebApplication app, CancellationToken ct)
    {
        if (!app.Services.GetRequiredService<IOptions<PostSearchOptions>>().Value.AnswersEnabled
            || !IsSearchAiEnabled(app.Configuration))
            return;

        var model = ParseRoute(app.Configuration[AnswerModel] ?? PostTagsConstants.DefaultModel)
            ?? throw new InvalidOperationException("Harvest:Search:AnswerModel must be a provider/model reference.");
        await using var scope = app.Services.CreateAsyncScope();
        await PostSearchPrompt.EnsureAsync(scope.ServiceProvider.GetRequiredService<IPromptsBroker>(), model.ToString(), ct);
    }

    internal static bool IsSearchAiEnabled(IConfiguration configuration) =>
        (configuration["HarvestSources:Audience"] is null or "internal") && configuration.GetValue<bool>(AiEnabledSetting);

    private static AiModelRef? ParseRoute(string route) =>
        AiModelRef.TryParse(route, out var model) && model is not null && !model.Provider.Any(char.IsWhiteSpace)
            && !model.Model.Any(char.IsWhiteSpace) ? model : null;

    private sealed class OpenAiPostSearchEmbeddings(AiModelRef model, string endpointHash, IEmbeddingGenerator<string, Embedding<float>> generator)
        : IPostSearchEmbeddings, IDisposable
    {
        public string Provider => model.Provider;
        public string Model => model.Model;
        public string CacheIdentity => $"{model}@{endpointHash}";

        public async Task<IReadOnlyList<ReadOnlyMemory<float>>> GenerateAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken) =>
            (await generator.GenerateAsync(inputs, cancellationToken: cancellationToken)).Select(embedding => embedding.Vector).ToArray();

        public void Dispose() => generator.Dispose();
    }
}
