using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Api.Configurations;

internal static class PostTagsConfiguration
{
    /// <summary>Composes the post-tags pass, its eval source and worker on a host whose shared AI is on.</summary>
    internal static void AddPostTagsAi(this WebApplicationBuilder builder)
    {
        if (!SharedAiConfiguration.IsEnabled(builder.Configuration))
            return;

        builder.Services.AddScfdPostTags()
            .BindConfiguration(PostTagsConstants.SectionName)
            .PostConfigure<IAiModelCaller>((options, caller) =>
            {
                options.Models = [.. options.Models
                    .Select(SharedAiConfiguration.ParseRoute)
                    .OfType<AiModelRef>()
                    .Where(model => caller.IsConfigured(model.Provider))
                    .Select(model => model.ToString())
                    .Distinct(StringComparer.Ordinal)];
            })
            .ValidateLease(PostTagsConstants.SectionName, options => options.LeaseDuration, options => options.Models)
            .ValidateOnStart();
        builder.Services.AddScfdPostTagsWorker();
    }
}
