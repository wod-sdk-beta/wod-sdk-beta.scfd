using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Inferences;
using WoW.Two.Sdk.Beta.Be.Ai.Module;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Configuration;
using WoW.Two.Sdk.Beta.Be.Foundation.Options;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace Scfd.Api.Configurations;

/// <summary>Composes the shared AI of the internal source host: the AI module's inference log on every internal host, so
/// each model pass's cost and latency read from it whatever the switch, and, behind <see cref="EnabledSetting"/>, the
/// providers and the runner every model pass calls.</summary>
/// <remarks>
///   - with the switch off the host keeps only the module's store, its migration set and <see cref="IInferencesBroker"/>:
///     no provider, runner, prompt registry, price book or evals, so every gate that asks for them still finds AI off
///   - the module's migration set applies with the host's own either way: at a local boot here, in the <c>migrate</c>
///     deploy step on a deployed host, so the log's tables exist wherever the log is read
///   - a local boot first moves a schema claim held under one of the host's former names to its own
/// </remarks>
internal static class SharedAiConfiguration
{
    internal const string EnabledSetting = "Scfd:Processing:Ai:Enabled";

    /// <summary>Names this host's applications before its current name, the part of the instance it claimed schemas as:
    /// <c>HarvestSources.Api</c> before the SCFD rename, then <c>SCFD.Api</c> from 2026-11-28 to 2026-11-30.</summary>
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

    /// <summary>Moves the <c>ai</c> schema's claim from one of this host's former names to its own name, through the SDK's
    /// <c>claim</c> verb, so a local database the host first migrated as <c>HarvestSources.Api</c> or <c>SCFD.Api</c>
    /// keeps one owner.</summary>
    /// <remarks>
    ///   - only a marker for the same set and owner kind, held by one of <see cref="FormerApplications"/> in this host's
    ///     environment, moves; a marker held by any other instance still stops the boot
    ///   - the SDK's <c>RenamedFrom</c> carries a set's former name, never an instance's, so a deployed database claimed under
    ///     a former name takes the <c>migrate claim</c> verb once before its <c>migrate</c> step
    ///   - the SDK's claim verb logs the move itself (Warning 3021), so this adds no log of its own
    /// </remarks>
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

    /// <summary>Gets the instances this host claimed schemas as under its former names: the same environment under each of
    /// <see cref="FormerApplications"/>, or none when the instance is not this host's derived one.</summary>
    internal static IReadOnlyList<string> FormerInstancesOf(string instance) =>
        instance.StartsWith(CurrentApplication + "@", StringComparison.Ordinal)
            ? [.. FormerApplications.Select(former => former + instance[CurrentApplication.Length..])]
            : [];

    /// <summary>Gets whether the host serves the internal audience, the one that composes the AI module.</summary>
    internal static bool IsInternal(IConfiguration configuration) => configuration["Scfd:Sources:Audience"] is null or "internal";

    internal static bool IsEnabled(IConfiguration configuration) =>
        IsInternal(configuration) && configuration.GetValue<bool>(EnabledSetting);

    internal static AiModelRef? ParseRoute(string route) =>
        AiModelRef.TryParse(route, out var model) && model is not null && !model.Provider.Any(char.IsWhiteSpace)
            && !model.Model.Any(char.IsWhiteSpace) ? model : null;

    /// <summary>Composes the AI module over SCFD's own database, with its <c>Ai:Module</c> settings.</summary>
    private static void AddAiModule(this IServiceCollection services) =>
        services.AddAi().BindConfiguration("Ai:Module")
            .Configure<IOptions<ScfdModuleOptions>>((options, scfd) => options.ConnectionString = scfd.Value.ConnectionString);

    /// <summary>Composes the module's read side alone: what <c>AddAi</c> registers, less every service of the call side.</summary>
    private static void AddInferenceLog(this IServiceCollection services)
    {
        var before = new HashSet<ServiceDescriptor>(services, ReferenceEqualityComparer.Instance);
        services.AddAiModule();
        foreach (var added in services.Where(descriptor => !before.Contains(descriptor) && IsCallSide(descriptor)).ToList())
            services.Remove(added);
    }

    /// <summary>Gets whether a service <c>AddAi</c> registers serves the call side: an AI contract other than the inference
    /// log (the runner, prompts, prices, evals), or a module type other than its store (the runner, the eval queue, the
    /// image loader). The runner needs a provider, so the host could not even build with it left in.</summary>
    private static bool IsCallSide(ServiceDescriptor descriptor) =>
        descriptor.ServiceType != typeof(IInferencesBroker)
        && (descriptor.ServiceType.Assembly == typeof(IInferencesBroker).Assembly
            || (descriptor.ServiceType.Assembly == typeof(AiModuleAssembly).Assembly
                && !typeof(DbContext).IsAssignableFrom(descriptor.ServiceType)));
}
