using SCFD.Api.Configurations;
using SCFD.Api.Entities;
using SCFD.Api.Extraction;
using SCFD.Api.Marketplace;
using SCFD.Api.Media;
using SCFD.Api.Ocharo;
using SCFD.Api.Pipelines;
using SCFD.Api.Processing;
using SCFD.Api.Sources;
using SCFD.Api.Subscriptions;
using SCFD.Api.Tagging;
using WoW.Two.Sdk.Beta.Be.Meta;

return await ServiceHost.RunAsync(args, builder => builder.Configure(), app => app.ConfigureAsync(),
    verbs => verbs
        .AddHostVerb(OcharoSetupVerb.Name, (services, verb, ct) =>
            OcharoSetupVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(MarketplaceSetupVerb.Name, (services, verb, ct) =>
            MarketplaceSetupVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(RentalTermsPromptVerb.Name, (services, verb, ct) =>
            RentalTermsPromptVerb.RunAsync(services, verb.Arguments, Console.OpenStandardInput(), verb.Output, verb.Error, ct))
        .AddHostVerb(PostTagsVerb.Name, (services, verb, ct) =>
            PostTagsVerb.RunAsync(services, verb.Arguments, Console.OpenStandardInput(), verb.Output, verb.Error, ct))
        .AddHostVerb(PostExtractionVerb.Name, (services, verb, ct) =>
            PostExtractionVerb.RunAsync(services, verb.Arguments, Console.OpenStandardInput(), verb.Output, verb.Error, ct))
        .AddHostVerb(EntitiesVerb.Name, (services, verb, ct) =>
            EntitiesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(ProcessingVerb.Name, (services, verb, ct) =>
            ProcessingVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(SourcesVerb.Name, (services, verb, ct) =>
            SourcesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(PipelinesVerb.Name, (services, verb, ct) =>
            PipelinesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(SubscriptionsVerb.Name, (services, verb, ct) =>
            SubscriptionsVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
        .AddHostVerb(AssetsVerb.Name, (services, verb, ct) =>
            AssetsVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)));

public partial class Program;
