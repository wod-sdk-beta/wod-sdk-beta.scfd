using Scfd.Api.Configurations;
using Scfd.Api.Subjects;
using Scfd.Api.Extraction;
using Scfd.Api.Marketplace;
using Scfd.Api.Media;
using Scfd.Api.Ocharo;
using Scfd.Api.Pipelines;
using Scfd.Api.Processing;
using Scfd.Api.Sources;
using Scfd.Api.Subscriptions;
using Scfd.Api.Tagging;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Observability.Logging;

// First, so a start that fails is reported as types and frames, without the exception's message.
ExceptionOutput.ReportCrashesWithoutMessages();

return await Verbs.RunAsync(args, builder => builder.Configure(), app => app.ConfigureAsync());

/// <summary>The deployed host's entry point.</summary>
// ReSharper disable once CheckNamespace
public partial class Program
{
    /// <summary>Gets the host's own verbs, each behind <see cref="ServiceVerbGuard"/>.</summary>
    public static ServiceVerbList Verbs { get; } = new ServiceVerbList("dotnet Scfd.Api.dll", "serves the API and runs its workers")
        .Add(OcharoSetupVerb.Name, (services, verb, ct) =>
            OcharoSetupVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(MarketplaceSetupVerb.Name, (services, verb, ct) =>
            MarketplaceSetupVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(RentalTermsPromptVerb.Name, (services, verb, ct) =>
            RentalTermsPromptVerb.RunAsync(services, verb.Arguments, Console.OpenStandardInput(), verb.Output, verb.Error, ct))
        .Add(PostTagsVerb.Name, (services, verb, ct) =>
            PostTagsVerb.RunAsync(services, verb.Arguments, Console.OpenStandardInput(), verb.Output, verb.Error, ct))
        .Add(PostExtractionVerb.Name, (services, verb, ct) =>
            PostExtractionVerb.RunAsync(services, verb.Arguments, Console.OpenStandardInput(), verb.Output, verb.Error, ct))
        .Add(SubjectsVerb.Name, (services, verb, ct) =>
            SubjectsVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(ProcessingVerb.Name, (services, verb, ct) =>
            ProcessingVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(ContentSourcesVerb.Name, (services, verb, ct) =>
            ContentSourcesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(PipelinesVerb.Name, (services, verb, ct) =>
            PipelinesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(SubscriptionsVerb.Name, (services, verb, ct) =>
            SubscriptionsVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .Add(AssetsVerb.Name, (services, verb, ct) =>
            AssetsVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct));
}
