using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Runs one claim: the step, the extraction, the fenced result write and the auto-off check.</summary>
internal sealed partial class WorkExecutor(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    WorkCompletion completion,
    IEnumerable<IStepBroker> brokers,
    IFetchClientFactory clients,
    IChallengeDetector challenges,
    IEnumerable<IBrowserRenderer> renderers,
    IPostExtractor extractor,
    IServiceProvider services,
    IOptions<ScfdEngineOptions> options,
    PipelineAutoOff autoOff,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<WorkExecutor> logger)
{
    /// <summary>Holds how long an item whose step has no broker here waits, and then waits for a host that has it.</summary>
    internal static readonly TimeSpan BrokerRetry = TimeSpan.FromSeconds(30);

    /// <summary>Runs one claim: the step, the extraction, the fenced result write and the auto-off check.</summary>
    internal async Task ExecuteAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["RunId"] = claim.Item.RunId,
            ["WorkItemId"] = claim.Item.WorkItemId,
        });
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lifetime.CancelAfter(options.Value.StepTimeout);
        var trace = new StepTrace(database, claim.Item, claim.Owner, clock, logger, cancellationToken);

        if (claim.Frozen.Type == WorkType.PostContentProcessing)
        {
            await ProcessSavedCaptureAsync(claim, trace, lifetime.Token, cancellationToken);
            return;
        }

        using HttpClient http = clients.CreateClient();
        var context = new EngineStepContext(claim.Plan, claim.Frozen.ContentSource, http, challenges, clock,
            timeProvider, renderers.FirstOrDefault(), claim.Frozen.Pipeline.Scope, trace)
        {
            Limits = claim.Frozen.Pipeline.Limits, RequestsLeft = claim.RequestsLeft, Adapter = claim.Frozen.Adapter,
            HostRequests = services.GetService<IFetchHostRepository>(),
        };
        StepResult result;
        bool resumableCapture = false;
        var readings = new List<(Capture Capture, PostEnvelope Envelope)>();

        try
        {
            IStepBroker? broker = brokers.SingleOrDefault(candidate => candidate.AdapterKey == claim.Frozen.AdapterKey
                && candidate.StepKey == claim.Item.StepKey);
            resumableCapture = (claim.Frozen.Type is WorkType.Capture or WorkType.Sweep) && claim.Frozen.Stage?.Parallel is not > 1
                && broker?.ShouldResumeAfterRateLimit is true;
            // Another host may have the step's broker: during a deployment an older release claims what a newer one queued.
            if (broker is null)
                result = new StepResult
                {
                    OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = RunStepTexts.BrokerMissing.ToText(),
                    IsDeferred = true, RetryAfter = BrokerRetry,
                };
            else if (claim.Plan.Requirements.RenderNeedType == RenderNeedType.Required && context.Browser is null)
                result = new StepResult { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = RunStepTexts.RendererMissing.ToText() };
            else if (broker.OperationKeys.Count > 0)
                result = await broker.ExecuteAsync(claim.Item, context, lifetime.Token);
            else
                result = await trace.RunAsync(claim.Item.StepKey, () => broker.ExecuteAsync(claim.Item, context, lifetime.Token),
                    value => new(value.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone
                            ? StepOperationStatus.Completed : StepOperationStatus.Failed,
                        Input: 1, Output: value.Captures.Count, Message: value.OutcomeType.ToString()));
            if (result.OutcomeType == FetchOutcomeType.RenderRequired && context.Browser is null)
                result = result with { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = RunStepTexts.RendererUnbound.ToText() };
            StepSignal? refusal = context.Signals.LastOrDefault(signal => WorkCompletion.IsRefusal(signal.OutcomeType));
            if (refusal is not null)
                result = result with { OutcomeType = refusal.OutcomeType, ChallengeType = refusal.ChallengeType, RetryAfter = refusal.RetryAfter, Captures = [], Next = [], Links = [] };

            if (result.OutcomeType == FetchOutcomeType.Ok && result.Captures.Count > 0)
            {
                var captures = claim.Frozen.Type == WorkType.PostPreviewCapture ? result.Captures
                    : result.Captures.Take(claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems).ToArray();
                await trace.RunAsync("normalize-capture", async () =>
                {
                    foreach (Capture capture in captures)
                    {
                        Result<PostEnvelope> extraction = await extractor.ExtractAsync(capture, new ExtractionRequest
                        {
                            AiModeType = AiModeType.Off,
                            IsAiAllowed = false,
                            IsAiWithinBudget = false,
                        }, lifetime.Token);
                        if (extraction is Result<PostEnvelope>.Success success)
                            readings.Add((capture, success.Value));
                        else
                            throw new InvalidOperationException(((Result<PostEnvelope>.Failure)extraction).Error.Message);
                    }

                    return readings.Count;
                }, count => new(Input: captures.Count, Output: count));
            }
            if (claim.Frozen.Type == WorkType.PostFollowUpCapture && result.OutcomeType == FetchOutcomeType.Ok && readings.Count == 0)
                result = result with { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = RunStepTexts.CaptureMissing.ToText() };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            result = new StepResult
            {
                OutcomeType = FetchOutcomeType.FetchTimeout, Message = RunStepTexts.StepTimedOut.ToText(), ResourceUsage = context.Observed,
            };
        }
        catch (Exception error)
        {
            string stackTrace = EngineExceptions.TraceOf(error);
            LogStepFailed(claim.Item.StepKey, claim.Item.RunId, ExceptionNames.NameOf(error), stackTrace);
            result = new StepResult
            {
                OutcomeType = FetchOutcomeType.UnexpectedContent, Message = RunStepTexts.StepUnreadable.ToText(),
                ResourceUsage = context.Observed,
            };
        }

        int? httpStatus = result.OutcomeType is FetchOutcomeType.NetworkError or FetchOutcomeType.FetchTimeout
            ? null : context.Signals.LastOrDefault()?.HttpStatus;
        bool failed = await CompleteTracedAsync(claim, result, readings, null, httpStatus, trace, cancellationToken,
            resumableCapture: resumableCapture);
        // After the commit, so the run's own transaction writes no schedule or pipeline row.
        if (failed)
            await autoOff.AfterFailedRunAsync(claim.Item.PipelineId, cancellationToken);
    }

    private async Task ProcessSavedCaptureAsync(
        WorkClaim claim,
        StepTrace trace,
        CancellationToken stepToken,
        CancellationToken ct)
    {
        CaptureProcessResult processed;

        try
        {
            processed = await CaptureProcessingService.ProcessAsync(database, services, claim.Frozen, claim.Item, trace, stepToken);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            processed = new(new StepResult { OutcomeType = FetchOutcomeType.FetchTimeout, Message = RunStepTexts.ProcessingTimedOut.ToText() },
                CanRetry: CaptureProcessors.Resolve(services, claim.Frozen.Stage)?.IsAiRequired is not true);
        }
        catch (Exception error)
        {
            LogSavedCaptureFailed(claim.Item.WorkItemId, claim.Item.RunId, ExceptionNames.NameOf(error));
            processed = new(new StepResult
                {
                    OutcomeType = FetchOutcomeType.UnexpectedContent,
                    Message = RunStepTexts.ProcessingUnreadable.ToText([("exception", ExceptionNames.NameOf(error))]),
                },
                CanRetry: CaptureProcessors.Resolve(services, claim.Frozen.Stage)?.IsAiRequired is not true);
        }

        await CompleteTracedAsync(claim, processed.StepResult, [], processed.Output, null, trace, ct, processed.CanRetry);
    }

    /// <returns>True only when this call wrote the run's terminal status and the run's verdict is failed.</returns>
    private async Task<bool> CompleteTracedAsync(
        WorkClaim claim,
        StepResult result,
        IReadOnlyList<(Capture Capture, PostEnvelope Envelope)> readings,
        JsonElement? processingOutput,
        int? httpStatus,
        StepTrace trace,
        CancellationToken ct,
        bool retryProcessing = true,
        bool resumableCapture = false)
    {
        string? operation = result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone ? claim.Frozen.Type switch
        {
            WorkType.PostPreviewCapture => "save-discoveries",
            WorkType.PostFollowUpCapture => "save-capture",
            WorkType.PostContentProcessing => processingOutput is not null ? "save-result" : null,
            _ => readings.Count > 0 ? "save-capture" : null,
        } : null;
        int? index = operation is null ? null : await trace.BeginAsync(operation);
        // The completion may wait long for its locks.
        await trace.PublishEndAsync();

        try
        {
            return await completion.CompleteAsync(claim, result, readings, processingOutput, httpStatus, trace, index, ct, retryProcessing,
                resumableCapture);
        }
        catch (Exception error) when (!ct.IsCancellationRequested
            && (error is WorkCompletion.StoreRefusalException || EngineExceptions.IsRejectedData(error)))
        {
            // The refused completion rolled back; a fresh fenced one fails the item, since the same data is refused again.
            LocalizableText message = WorkCompletion.RefusalMessage(error);
            LogResultRefused(claim.Item.WorkItemId, claim.Item.RunId, ExceptionNames.NameOf(error));
            if (index is int refusedOperation)
                trace.End(refusedOperation, new(StepOperationStatus.Failed, Message: trace.Refused is { } captures ? RunStepTexts.Pair.ToText([("first", message), ("second", captures)]) : message));
            StepResult refused = result with
            {
                OutcomeType = FetchOutcomeType.UnexpectedContent, Message = message, ChallengeType = null, Captures = [], Next = [],
                Links = [], CompletionReasonType = null, RetryAfter = null,
            };

            return await completion.CompleteAsync(claim, refused, [], null, httpStatus, trace, null, ct, retryProcessing, resumableCapture);
        }
        catch (Exception error) when (index.HasValue && !ct.IsCancellationRequested)
        {
            trace.End(index.Value, StepTrace.Failure(error));
            await trace.PublishAsync();
            throw;
        }
    }

    [LoggerMessage(EventId = 1014, Level = LogLevel.Error,
        Message = "SCFD step {StepKey} failed in run {RunId} ({ExceptionType})\n{StackTrace}")]
    private partial void LogStepFailed(
        string stepKey,
        Guid runId,
        string exceptionType,
        string stackTrace);

    [LoggerMessage(EventId = 1015, Level = LogLevel.Error,
        Message = "Saved capture processing failed for work item {WorkItemId} in run {RunId} ({ExceptionType})")]
    private partial void LogSavedCaptureFailed(
        Guid workItemId,
        Guid runId,
        string exceptionType);

    [LoggerMessage(EventId = 1016, Level = LogLevel.Warning,
        Message = "The store refused a result of work item {WorkItemId} in run {RunId} ({ExceptionType})")]
    private partial void LogResultRefused(
        Guid workItemId,
        Guid runId,
        string exceptionType);
}
