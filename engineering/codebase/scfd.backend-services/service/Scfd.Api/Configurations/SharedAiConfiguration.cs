using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Configuration;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace Scfd.Api.Configurations;

/// <summary>Composes the internal host's shared AI, switched by <see cref="EnabledSetting"/>.</summary>
/// <remarks>Described in <c>engineering/development/ai-operations.md</c> § Shared AI on the host.</remarks>
internal static class SharedAiConfiguration
{
    internal const string EnabledSetting = "Scfd:Processing:Ai:Enabled";

    /// <summary>Names this host's former applications, whose schema claims the host takes over.</summary>
    internal static readonly string[] FormerApplications = ["HarvestSources.Api", "SCFD.Api"];

    private const string CurrentApplication = "Scfd.Api";

    internal static void AddRentalTermsAi(this WebApplicationBuilder builder)
    {
        if (!IsInternal(builder.Configuration))
            return;

        if (!IsEnabled(builder.Configuration))
        {
            builder.Services.AddInferenceLog();
            return;
        }

        builder.Services.AddAiProviders(builder.Configuration);
        builder.Services.AddAiModule();
        builder.Services.AddValidatedSettings<RentalTermsOptions>(builder.Configuration, RentalTermsOptions.SectionName,
            rules => rules.PostConfigure<IAiModelCaller>((options, caller) =>
            {
                options.Models = [.. options.Models
                    .Select(ParseRoute)
                    .OfType<AiModelRef>()
                    .Where(model => caller.IsConfigured(model.Provider))
                    .Select(model => model.ToString())
                    .Distinct(StringComparer.Ordinal)];
            }));
    }

    internal static async Task MigrateRentalTermsAiLocallyAsync(this WebApplication app, CancellationToken ct)
    {
        if (!IsInternal(app.Configuration) || app.Configuration.IsDeployed())
            return;

        var runner = app.Services.GetRequiredService<IMigrationSetRegistry>().GetRunner(AiModuleConstants.MigrationSetName);
        var options = app.Services.GetRequiredService<IOptionsMonitor<MigrationOptions>>().Get(AiModuleConstants.MigrationSetName);
        await AdoptFormerClaimAsync(runner, options, ct);
        (await runner.ApplyPendingAsync("startup", ct)).ValueOrThrow();
    }

    /// <summary>Moves the <c>ai</c> schema's claim from a former host name to the current one.</summary>
    private static async Task AdoptFormerClaimAsync(IMigrationRunnerService runner, MigrationOptions options,
        CancellationToken ct)
    {
        var marker = (await runner.CheckLevelAsync(ct)).ValueOrThrow().SchemaOwner;
        if (marker is null || options.SchemaOwner is not { } owner || options.OwnerInstance is not { } instance
            || marker.SetName != options.SetName || marker.Owner != owner
            || !FormerInstancesOf(instance).Contains(marker.Instance, StringComparer.Ordinal))
            return;

        // Bridge until the core SDK's migration options take a former owner instance; then this takeover goes.
        (await runner.ClaimSchemaAsync(owner, instance, ct)).ValueOrThrow();
    }

    /// <summary>Gets the instances this host claimed schemas as under its former names, or none.</summary>
    internal static IReadOnlyList<string> FormerInstancesOf(string instance) =>
        instance.StartsWith(CurrentApplication + "@", StringComparison.Ordinal)
            ? [.. FormerApplications.Select(former => former + instance[CurrentApplication.Length..])]
            : [];

    /// <summary>Gets whether the host serves the internal audience, the one that composes the AI module.</summary>
    internal static bool IsInternal(IConfiguration configuration) =>
        ScfdSourcesSettings.ReadAudience(configuration) is ContentSourceAudienceType.Internal;

    internal static bool IsEnabled(IConfiguration configuration) =>
        IsInternal(configuration) && configuration.GetValue<bool>(EnabledSetting);

    internal static AiModelRef? ParseRoute(string route) =>
        AiModelRef.TryParse(route, out var model) && model is not null && !model.Provider.Any(char.IsWhiteSpace)
            && !model.Model.Any(char.IsWhiteSpace) ? model : null;

    /// <summary>Refuses, when the host starts, a lease shorter than the longest call of one of its routes.</summary>
    /// <remarks>Past the lease a second worker pays for the post (<c>packages/Module/Tagging/tagging.md</c>).</remarks>
    internal static OptionsBuilder<T> ValidateLease<T>(this OptionsBuilder<T> builder, string section, Func<T, TimeSpan> lease,
        Func<T, IReadOnlyList<string>> models) where T : class =>
        builder.Validate<IOptions<AiModuleOptions>, IOptions<AiProvidersOptions>>(
            (options, module, providers) => models(options).All(route => lease(options) >= LongestCall(route, module.Value, providers.Value)),
            $"{section}:LeaseDuration must last at least one model call with its retries: Ai:Providers:*:TimeoutSeconds, Ai:Module:RetriesPerModel.");

    /// <summary>Returns how long a route's call lasts when every try times out, the waits between them included.</summary>
    internal static TimeSpan LongestCall(string route, AiModuleOptions module, AiProvidersOptions providers)
    {
        var provider = providers.Providers.GetValueOrDefault(route.Split('/')[0]) ?? new AiProviderOptions();
        return (module.RetriesPerModel + 1) * TimeSpan.FromSeconds(provider.TimeoutSeconds)
            + Enumerable.Range(0, module.RetriesPerModel).Aggregate(TimeSpan.Zero, (sum, retry) => sum + module.RetryDelay * (1 << retry));
    }

    /// <summary>Composes the AI module over SCFD's own database, with its <c>Ai:Module</c> settings.</summary>
    private static void AddAiModule(this IServiceCollection services) =>
        services.AddAi().BindConfiguration("Ai:Module")
            .Configure<IOptions<ScfdModuleOptions>>((options, scfd) => options.ConnectionString = scfd.Value.ConnectionString);

    /// <summary>Composes the module's read side alone: what <c>AddAi</c> registers, less the call side.</summary>
    private static void AddInferenceLog(this IServiceCollection services)
    {
        var before = new HashSet<ServiceDescriptor>(services, ReferenceEqualityComparer.Instance);
        services.AddAiModule();
        foreach (var added in services.Where(descriptor => !before.Contains(descriptor) && IsCallSide(descriptor)).ToList())
            services.Remove(added);
    }

    /// <summary>Gets whether a service <c>AddAi</c> registers serves the call side, not the inference log.</summary>
    private static bool IsCallSide(ServiceDescriptor descriptor) =>
        descriptor.ServiceType != typeof(IInferencesBroker)
        && (descriptor.ServiceType.Assembly == typeof(IInferencesBroker).Assembly
            || (descriptor.ServiceType.Assembly == typeof(AiModuleAssembly).Assembly
                && !typeof(DbContext).IsAssignableFrom(descriptor.ServiceType)));
}
