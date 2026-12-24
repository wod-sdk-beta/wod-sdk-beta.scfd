using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Evals;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Registers the Layer 1 post-tags pass over an existing SCFD module with its post store.</summary>
public static class ScfdPostTagsServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IPostTagsBroker"/> and the <c>scfd:post:</c> eval source; starts no work.</summary>
    /// <remarks>Needs <see cref="PostTagsOptions.Enabled"/> set and the shared AI module (<c>AddAi</c>).</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The options builder; the host binds <see cref="PostTagsConstants.SectionName"/> through it.</returns>
    public static OptionsBuilder<PostTagsOptions> AddScfdPostTags(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddScfdPosts();
        services.AddScfdProcessingBudget();
        services.TryAddScoped<IPostTagsBroker, PostTagsBroker>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IEvalSubjectSource, PostTagsSubjectSource>());
        return services.AddOptions<PostTagsOptions>()
            .PostConfigure(options =>
            {
                if (options.Models.Length == 0)
                    options.Models = [PostTagsConstants.DefaultModel];
            })
            .Validate(options => options.MaxTextChars is >= 200 and <= 100_000, "Scfd:Processing:Tags:MaxTextChars must be 200 to 100,000.")
            .Validate(options => options.BatchSize is >= 1 and <= 100, "Scfd:Processing:Tags:BatchSize must be 1 to 100.")
            .Validate(options => options.MaxInvalidAnswers >= 1, "Scfd:Processing:Tags:MaxInvalidAnswers must be 1 or more.")
            .Validate(options => options.PromptVersion is null or > 0, "Scfd:Processing:Tags:PromptVersion must be positive.")
            .Validate(options => options.PollInterval > TimeSpan.Zero && options.RetryDelay > TimeSpan.Zero
                && options.LeaseDuration >= TimeSpan.FromSeconds(10), "Scfd:Processing:Tags intervals must be positive; a lease lasts 10 seconds or more.");
    }

    /// <summary>Opts into the worker that drains the post-tags queue; it idles unless tagging is on.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdPostTagsWorker(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddHostedService<PostTagsWorker>();
        return services;
    }
}
