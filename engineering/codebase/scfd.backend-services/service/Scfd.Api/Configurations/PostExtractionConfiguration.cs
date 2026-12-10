using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace Scfd.Api.Configurations;

internal static class PostExtractionConfiguration
{
    /// <summary>Composes Layer 2 extraction, its demand gate and worker on a host whose shared AI is on.</summary>
    internal static void AddPostExtractionAi(this WebApplicationBuilder builder)
    {
        if (!SharedAiConfiguration.IsEnabled(builder.Configuration))
            return;

        builder.Services.AddScfdPostExtraction()
            .BindConfiguration(PostExtractionConstants.SectionName)
            .PostConfigure<IAiModelCaller>((options, caller) =>
            {
                options.Models = [.. options.Models
                    .Select(SharedAiConfiguration.ParseRoute)
                    .OfType<AiModelRef>()
                    .Where(model => caller.IsConfigured(model.Provider))
                    .Select(model => model.ToString())
                    .Distinct(StringComparer.Ordinal)];
            })
            .ValidateOnStart();
        builder.Services.AddScfdPostExtractionWorker();
    }
}
