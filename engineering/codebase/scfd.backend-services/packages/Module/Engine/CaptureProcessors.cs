using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Resolves a Post Content Processing stage's processor and the key its results are stored under.</summary>
internal static class CaptureProcessors
{
    internal static string ResolveKey(PipelineStageOptions? options)
    {
        return options?.Processor ?? ICaptureProcessor.DefaultKey;
    }

    internal static ICaptureProcessor? Resolve(IServiceProvider services, PipelineStageOptions? options)
    {
        return services.GetKeyedService<ICaptureProcessor>(ResolveKey(options));
    }

    /// <summary>Names a stored result by its processor, and by the model route when a model processor ran.</summary>
    internal static string ResultKey(PipelineStageOptions? options)
    {
        string key = ResolveKey(options);

        if (key == ICaptureProcessor.DefaultKey)
            return key;

        if (!string.IsNullOrWhiteSpace(options?.Model))
            key += $":{options.Model}";

        return options?.PromptVersion is { } version ? $"{key}:prompt-{version}" : key;
    }

    /// <summary>Checks a processor against the source and its stage settings.</summary>
    /// <param name="processor">The stage's processor; none when unregistered.</param>
    /// <param name="source">The source as it stands now.</param>
    /// <param name="options">The stage settings.</param>
    internal static AppError? Preflight(
        ICaptureProcessor? processor,
        ContentSourceModel source,
        PipelineStageOptions options)
    {
        return ContentSourceError(processor, source) ?? processor!.ValidateConfiguration(options);
    }

    private static AppError? ContentSourceError(ICaptureProcessor? processor, ContentSourceModel source)
    {
        return processor is null ? EngineErrorTexts.ProcessorMissing.ToError(AppErrorType.Conflict)
            : !processor.CanServe(source) ? EngineErrorTexts.ProcessorUnsupported.ToError(AppErrorType.Validation)
            : null;
    }

    internal static async Task<AppError?> PreflightAsync(
        ICaptureProcessor? processor,
        ContentSourceModel source,
        PipelineStageOptions options,
        CancellationToken ct)
    {
        return ContentSourceError(processor, source) ?? await processor!.ValidateConfigurationAsync(options, ct);
    }

    /// <summary>Lists the registered processors by key, each once, with the name the console shows.</summary>
    internal static IReadOnlyDictionary<string, string> PublicLabels(IServiceProvider services, ContentSourceModel source)
    {
        return new SortedDictionary<string, string>(services.GetKeyedServices<ICaptureProcessor>(KeyedService.AnyKey)
            .Where(processor => processor.CanServe(source))
            .DistinctBy(processor => processor.Key, StringComparer.Ordinal)
            .ToDictionary(processor => processor.Key, processor => processor.Label, StringComparer.Ordinal), StringComparer.Ordinal);
    }

    internal static bool IsRegistered(IServiceProviderIsKeyedService services, string key)
    {
        return services.IsKeyedService(typeof(ICaptureProcessor), key);
    }
}
