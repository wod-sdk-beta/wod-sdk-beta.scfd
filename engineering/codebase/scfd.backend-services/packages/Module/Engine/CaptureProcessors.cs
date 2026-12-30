using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Resolves a Post Content Processing stage's processor and the key its results are stored under.</summary>
internal static class CaptureProcessors
{
    internal static string ResolveKey(PipelineStageOptions? options) => options?.Processor ?? ICaptureProcessor.DefaultKey;

    internal static ICaptureProcessor? Resolve(IServiceProvider services, PipelineStageOptions? options) =>
        services.GetKeyedService<ICaptureProcessor>(ResolveKey(options));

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

    /// <summary>Checks a processor against the source's current mode and its stage settings.</summary>
    /// <param name="processor">The stage's processor; none when unregistered.</param>
    /// <param name="source">The source as it stands now.</param>
    /// <param name="options">The stage settings.</param>
    /// <param name="automatic">Whether a schedule, not a person, started the work.</param>
    internal static AppError? Preflight(
        ICaptureProcessor? processor,
        ContentSourceModel source,
        PipelineStageOptions options,
        bool automatic = false) =>
        ContentSourceError(processor, source, automatic) ?? processor!.ValidateConfiguration(options);

    private static AppError? ContentSourceError(
        ICaptureProcessor? processor,
        ContentSourceModel source,
        bool automatic) =>
        processor is null ? EngineErrorTexts.ProcessorMissing.ToError(AppErrorType.Conflict)
        : !processor.CanServe(source) ? EngineErrorTexts.ProcessorUnsupported.ToError(AppErrorType.Validation)
        : processor.IsAiRequired && source.ModelProcessingModeType == ModelProcessingModeType.Off
            ? EngineErrorTexts.ModelProcessingOff.ToError(AppErrorType.Forbidden)
        : processor.IsAiRequired && automatic && source.ModelProcessingModeType != ModelProcessingModeType.Auto
            ? EngineErrorTexts.ModelProcessingManual.ToError(AppErrorType.Forbidden)
        : null;

    internal static async Task<AppError?> PreflightAsync(
        ICaptureProcessor? processor,
        ContentSourceModel source,
        PipelineStageOptions options,
        CancellationToken ct,
        bool automatic = false) =>
        ContentSourceError(processor, source, automatic) ?? await processor!.ValidateConfigurationAsync(options, ct);

    /// <summary>Lists the registered processors by key, each once, with the name the console shows.</summary>
    internal static IReadOnlyDictionary<string, LocalizedText> PublicLabels(IServiceProvider services, ContentSourceModel source) =>
        new SortedDictionary<string, LocalizedText>(services.GetKeyedServices<ICaptureProcessor>(KeyedService.AnyKey)
            .Where(processor => processor.CanServe(source))
            .DistinctBy(processor => processor.Key, StringComparer.Ordinal)
            .ToDictionary(processor => processor.Key, processor => processor.Label, StringComparer.Ordinal), StringComparer.Ordinal);

    internal static bool IsRegistered(IServiceProviderIsKeyedService services, string key) =>
        services.IsKeyedService(typeof(ICaptureProcessor), key);
}
