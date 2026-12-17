using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Api.Configurations;

internal static class PipelineStageConfiguration
{
    internal static void AddProcessingModels(this WebApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection("Scfd:Processing:OpenAi");
        var apiKey = options["ApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
            return;

        var models = options.GetSection("Models").Get<string[]>() ?? [];
        foreach (string model in models.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal))
        {
            builder.Services.AddKeyedSingleton<IChatClient>(model, (_, _) =>
            {
                var client = new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions
                {
                    Endpoint = new Uri("https://api.openai.com/v1"),
                    RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
                    NetworkTimeout = TimeSpan.FromSeconds(30),
                });
                return client.GetChatClient(model).AsIChatClient();
            });
        }
    }

    /// <summary>Seeds the configured stage schedules of pipelines whose source the host's sync accepted.</summary>
    /// <remarks>Does nothing for an empty list; an entry for a source this host did not load is skipped.</remarks>
    /// <param name="app">The application.</param>
    /// <param name="acceptedContentSourceIds">The ids of the sources the sync accepted.</param>
    /// <param name="ct">The token that cancels the seed.</param>
    internal static async Task SeedPipelineStagesAsync(this WebApplication app, IReadOnlyList<Guid> acceptedContentSourceIds,
        CancellationToken ct)
    {
        var entries = app.Configuration.GetSection("Scfd:PipelineStages").Get<StageSeed[]>() ?? [];

        if (entries.Length == 0 || acceptedContentSourceIds.Count == 0)
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        foreach (var entry in entries)
        {
            Guid? id = entry.PipelineId ?? await stages.FindSectionAsync(entry.ContentSource, entry.SectionUrl, ct);

            if (id is null || await registry.GetPipelineAsync(id.Value, ct) is not Result<PipelineModel>.Success { Value: var pipeline }
                || await registry.GetContentSourceAsync(pipeline.ContentSourceId, ct) is not Result<ContentSourceModel>.Success { Value: var source })
            {
                app.Logger.LogWarning("No unique registered source section matches a Scfd:PipelineStages entry.");
                continue;
            }
            if (!acceptedContentSourceIds.Contains(source.Id))
            {
                app.Logger.LogWarning("A Scfd:PipelineStages entry names a source this host has not loaded.");
                continue;
            }

            foreach (var schedule in entry.Schedules)
            {
                if (await stages.SaveAsync(pipeline, source, schedule, seedOnly: true, ct) is Result<bool>.Failure failure)
                    throw new InvalidOperationException($"Malformed stage settings for section '{pipeline.Id}': {failure.Error.Message}");
            }
        }
    }

    internal sealed record StageSeed
    {
        public Guid? PipelineId { get; init; }
        [ConfigurationKeyName("Source")]
        public string? ContentSource { get; init; }
        public string? SectionUrl { get; init; }
        public ScheduleDeclaration[] Schedules { get; init; } = [];
    }
}
