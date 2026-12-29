using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Registers the Layer 2 extraction over an existing SCFD module with its post store.</summary>
public static class ScfdPostExtractionServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IPostExtractionBroker"/> and the configured demand gate; starts no work.</summary>
    /// <remarks>A host's own <see cref="IPostExtractionDemand"/> registered before this call stays.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The options builder, to bind <see cref="PostExtractionConstants.SectionName"/>.</returns>
    public static OptionsBuilder<PostExtractionOptions> AddScfdPostExtraction(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddScfdPosts();
        services.AddScfdProcessingBudget();
        services.TryAddSingleton<IPostExtractionDemand, ConfiguredPostExtractionDemand>();
        services.TryAddScoped<IPostExtractionBroker, PostExtractionBroker>();
        return services.AddOptions<PostExtractionOptions>()
            .PostConfigure(options =>
            {
                if (options.Models.Length == 0)
                    options.Models = [PostExtractionConstants.DefaultModel];
            })
            .Validate(options => options.Wanted.All(PostExtractionDemand.IsValid),
                "Scfd:Processing:Extraction:Wanted takes { subjectType: event | listing, domain: a taxonomy key } pairs.")
            .Validate(options => options.PromptVersions.All(pin => PostExtractionConstants.UseCases.Contains(pin.Key) && pin.Value > 0),
                "Scfd:Processing:Extraction:PromptVersions pins a positive version per extract-event or extract-listing.")
            .Validate(options => options.MaxTextChars is >= 200 and <= 100_000, "Scfd:Processing:Extraction:MaxTextChars must be 200 to 100,000.")
            .Validate(options => options.BatchSize is >= 1 and <= 100, "Scfd:Processing:Extraction:BatchSize must be 1 to 100.")
            .Validate(options => options.MaxInvalidAnswers >= 1, "Scfd:Processing:Extraction:MaxInvalidAnswers must be 1 or more.")
            .Validate(options => options.PollInterval > TimeSpan.Zero && options.RetryDelay > TimeSpan.Zero
                && options.LeaseDuration >= TimeSpan.FromSeconds(10), "Scfd:Processing:Extraction intervals must be positive; a lease lasts 10 seconds or more.");
    }

    /// <summary>Opts into the extraction queue worker; it idles while the engine worker is off.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdPostExtractionWorker(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddHostedService<PostExtractionWorker>();
        return services;
    }
}
