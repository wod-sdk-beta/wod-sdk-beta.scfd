using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.RealEstate.Api.Configurations;

internal static class PostSearchConfiguration
{
    private const string AiEnabledSetting = "Scfd:Processing:Ai:Enabled";
    private const string AnswerModel = PostSearchOptions.SectionName + ":AnswerModel";

    internal static void AddPostSearchOptions(this WebApplicationBuilder builder)
    {
        if (ScfdSourcesSettings.ReadAudience(builder.Configuration) is not ContentSourceAudienceType.Internal)
            return;

        builder.Services.AddOptions<PostSearchOptions>().BindConfiguration(PostSearchOptions.SectionName);
    }

    internal static async Task EnsurePostSearchPromptAsync(this WebApplication app, CancellationToken ct)
    {
        if (!app.Services.GetRequiredService<IOptions<PostSearchOptions>>().Value.AnswersEnabled
            || !IsSearchAiEnabled(app.Configuration))
            return;

        var model = ParseRoute(app.Configuration[AnswerModel] ?? PostTagsConstants.DefaultModel)
            ?? throw new InvalidOperationException("SCFD needs a provider/model reference in Scfd:Search:AnswerModel.");
        await using var scope = app.Services.CreateAsyncScope();
        await PostSearchPrompt.EnsureAsync(scope.ServiceProvider.GetRequiredService<IPromptsBroker>(), model.ToString(), ct);
    }

    internal static bool IsSearchAiEnabled(IConfiguration configuration)
    {
        return ScfdSourcesSettings.ReadAudience(configuration) is ContentSourceAudienceType.Internal
            && configuration.GetValue<bool>(AiEnabledSetting);
    }

    private static AiModelRef? ParseRoute(string route)
    {
        return AiModelRef.TryParse(route, out var model) && model is not null && !model.Provider.Any(char.IsWhiteSpace)
            && !model.Model.Any(char.IsWhiteSpace) ? model : null;
    }
}
