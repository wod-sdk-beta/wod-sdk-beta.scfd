using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Runs a claimed item's capture processor over its saved reading, never the marketplace.</summary>
internal static class CaptureProcessingService
{
    internal static IReadOnlyList<string> OperationKeys(ICaptureProcessor? processor) =>
        ["load-capture", "deserialize-capture",
            .. (processor?.OperationKeys is { Count: > 0 } keys ? keys : ["process-capture"]),
            "save-result"];

    internal static async Task<CaptureProcessResult> ProcessAsync(
        NpgsqlDataSource database,
        IServiceProvider services,
        FrozenRun frozen,
        StepItem item,
        StepTrace trace,
        CancellationToken ct)
    {
        var processor = CaptureProcessors.Resolve(services, frozen.Stage);

        if (processor is null)
            return new(new StepResult { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = EngineErrorTexts.ProcessorMissing.ToText() });

        // Source opt-out applies to already queued work too; the frozen run is provenance, not the current switch.
        var registry = services.GetRequiredService<IRegistrationBroker>();

        if (await registry.GetContentSourceAsync(frozen.ContentSource.Id, ct) is not Result<ContentSourceModel>.Success { Value: var source })
            return new(new StepResult { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = RunStepTexts.SourceMissing.ToText() });

        // A manual source keeps a run started by hand, but no longer a scheduled one queued before the switch.
        bool automatic = source.ModelProcessingModeType == ModelProcessingModeType.Manual
            && await PostgresProcessingRepository.IsScheduledAsync(database, item.RunId, ct);

        if (CaptureProcessors.Preflight(processor, source, frozen.Stage!, automatic) is { } error)
            return new(new StepResult { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = LocalizableText.Of(error) });

        var (capture, link) = PostgresProcessingRepository.InputIds(item);
        var reading = await trace.RunAsync("load-capture",
            () => PostgresProcessingRepository.LoadReadingAsync(database, frozen, item, capture, link, ct),
            value => new(value is null ? StepOperationStatus.Skipped : StepOperationStatus.Completed,
                Input: 1, Output: value is null ? 0 : 1,
                Message: value is null ? RunStepTexts.CaptureOutdated.ToText() : null));

        if (reading is null)
            return new(new StepResult { OutcomeType = FetchOutcomeType.Gone, Message = RunStepTexts.CaptureOutdated.ToText() });

        var saved = reading.Value;
        var envelope = await trace.RunAsync("deserialize-capture", () =>
            Task.FromResult(JsonSerializer.Deserialize<PostEnvelope>(saved.Fields, JsonOptionsConstants.Default) ?? throw new JsonException()),
            _ => new(Input: 1, Output: 1));
        var input = new CaptureProcessInput(source, saved.PostId, link, capture,
            envelope.Title, envelope.Text, envelope.Language, envelope.Extras, frozen.Stage?.Model, trace, frozen.Stage?.PromptVersion);

        return processor.OperationKeys.Count > 0
            ? await processor.ProcessAsync(input, ct)
            : await trace.RunAsync("process-capture", () => processor.ProcessAsync(input, ct),
                result => new(Input: 1, Output: result.Output is null ? 0 : 1));
    }
}
