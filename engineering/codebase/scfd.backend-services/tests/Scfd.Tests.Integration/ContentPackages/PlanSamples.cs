using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Builds one package, its adapter and its pipeline plan for the tests of the plan's sync.</summary>
internal static class PlanSamples
{
    /// <summary>Holds the key of the source the plan collects.</summary>
    internal const string SourceKey = "market_site";

    /// <summary>Holds the origin of the source's URLs.</summary>
    internal const string Origin = "https://market_site.example/";

    /// <summary>Gets the package that declares the source.</summary>
    internal static ContentPackageDeclaration Package { get; } =
        PackageSamples.Package([PackageSamples.Publisher("market", "Market")], [PackageSamples.Source(SourceKey, "market")]);

    /// <summary>Gets the target of the stalls section.</summary>
    internal static PipelineTargetSpec Stalls { get; } = Target("stalls");

    /// <summary>Gets the target of the fruit section.</summary>
    internal static PipelineTargetSpec Fruit { get; } = Target("fruit");

    /// <summary>Builds the source's plan over targets.</summary>
    /// <param name="targets">The targets, in the order they are declared.</param>
    internal static PipelinePlanDeclaration Plan(params PipelineTargetSpec[] targets)
    {
        return new() { ContentSourceKey = new ContentSourceKey(SourceKey), Targets = targets };
    }

    /// <summary>Builds a target: a capture every two hours and a nightly check.</summary>
    /// <param name="key">The target's key, which is also its section and its path.</param>
    internal static PipelineTargetSpec Target(string key)
    {
        return new()
        {
            Key = key, Name = "Market · " + key, Url = Origin + key, Selection = new() { Section = key },
            Limits = new() { MaxPages = 5, MaxItems = 60, MaxRequests = 70, MaxDuration = TimeSpan.FromMinutes(20) },
            Operations =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 3 * * *" },
            ],
        };
    }

    /// <summary>Loads the package, its adapter and its plans, as a source's registration does.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="plans">The plans, in the order they are registered.</param>
    internal static void Load(IServiceCollection services, params PipelinePlanDeclaration[] plans)
    {
        services.AddSingleton(Package);
        services.UseReader(new SiteAdapter(), SourceKey).AddSingleton<IStepBroker>(new IdleStep());
        foreach (var plan in plans)
            services.AddSingleton(plan);
    }

    /// <summary>Runs the adapter's one step and finds nothing.</summary>
    private sealed class IdleStep : IStepBroker
    {
        /// <inheritdoc />
        public string AdapterKey => "plan-fixture";

        /// <inheritdoc />
        public string StepKey => "list";

        /// <inheritdoc />
        public Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new StepResult { OutcomeType = FetchOutcomeType.Ok });
        }
    }

    /// <summary>Serves every page source with a capture and a check, and refuses more than 100 pages a run.</summary>
    internal sealed class SiteAdapter : ISourceAdapter, IContentSourcePipelineValidator
    {
        /// <summary>Gets the work kinds the adapter has steps for.</summary>
        internal IReadOnlyList<WorkType> Types { get; init; } = [WorkType.Capture, WorkType.Check];

        /// <inheritdoc />
        public string Key => "plan-fixture";

        /// <inheritdoc />
        public bool CanServe(ContentSourceModel source)
        {
            return source.Url.Host.EndsWith(".example", StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public AdapterDescriptor Describe(ContentSourceModel source)
        {
            return new()
            {
                Steps = [new() { Key = "list", RoleType = StepRoleType.Enumerate }],
                Plans = Types.ToDictionary(type => type, IReadOnlyList<string> (_) => ["list"]),
            };
        }

        /// <inheritdoc />
        public Result ValidatePipeline(
            ContentSourceModel source,
            PipelineScope scope,
            PipelineLimits limits)
        {
            return limits.MaxPages > 50
                ? Result.Fail(RegistrationErrors.Invalid("The site lists 50 pages."))
                : Result.Ok();
        }
    }
}
