using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Budgets;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Produces reviewable rental terms from the description in a saved OLX capture.</summary>
internal sealed class RentalTermsV2Processor(IServiceProvider services, IOptions<RentalTermsOptions> options) : ICaptureProcessor
{
    private const int MaxInputLength = 12_000;

    /// <summary>Holds the share of a step the wait for room may take: a call the step's end cuts off is final.</summary>
    private const double MaxWaitShare = 1.0 / 3;

    /// <inheritdoc />
    public string Key => RentalTermsDefinition.ProcessorKey;

    /// <inheritdoc />
    public LocalizedText Label { get; } = ScfdLocalizedText.Of("Rental terms with evidence",
        ru: "Условия аренды с цитатами", uz: "Ijara shartlari iqtiboslar bilan");

    /// <inheritdoc />
    public bool IsAiRequired => true;

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) =>
        source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost is "www.olx.uz" or "olx.uz";

    /// <inheritdoc />
    public IReadOnlyList<string> OperationKeys => ["resolve-model", "resolve-prompt", "call-model", "validate-result"];

    /// <inheritdoc />
    public AppError? ValidateConfiguration(PipelineStageOptions stage) => ConfigurationError(stage.Model, stage.PromptVersion);

    /// <inheritdoc />
    public async Task<AppError?> ValidateConfigurationAsync(PipelineStageOptions stage, CancellationToken cancellationToken = default)
    {
        if (ValidateConfiguration(stage) is { } error)
            return error;

        return await ResolvePromptHashAsync(stage.Model!, stage.PromptVersion!.Value, cancellationToken) is null
            ? RentalTermsTexts.PromptUnavailable.ToError(AppErrorType.Conflict)
            : null;
    }

    /// <inheritdoc />
    public async Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
    {
        var error = await input.Trace.RunOperationAsync("resolve-model",
            () => Task.FromResult(ValidateInput(input)),
            result => result is null ? new() : new(StepOperationStatus.Failed, Message: LocalizableText.Of(result)));

        if (error is not null)
            return Failure(FetchOutcomeType.CapabilityUnavailable, LocalizableText.Of(error));

        if (string.IsNullOrWhiteSpace(input.Text))
            return await input.Trace.RunOperationAsync("call-model",
                () => Task.FromResult(Complete(input, RentalTermsAnswer.Empty, truncated: false, run: null)),
                _ => new(StepOperationStatus.Skipped, Input: 0, Message: RentalTermsTexts.SavedDescriptionMissing.ToText()));

        // A newer capture whose description did not change keeps the answer already checked, so the model is not paid again.
        if (await PostgresProcessingRepository.FindReusableAsync(services, input, Key, DescriptionHash(input.Text), cancellationToken) is { } stored)
            return await input.Trace.RunOperationAsync("call-model", () => Task.FromResult(Reused(stored)),
                _ => new(StepOperationStatus.Skipped, Input: 1, Output: 1,
                    Message: RentalTermsTexts.AnswerReused.ToText()));

        string route = input.Model!;
        int version = input.PromptVersion!.Value;
        string? promptHash = await input.Trace.RunOperationAsync("resolve-prompt",
            () => ResolvePromptHashAsync(route, version, cancellationToken),
            hash => hash is null ? new(StepOperationStatus.Failed, Message: RentalTermsTexts.PromptUnavailable.ToText()) : new());

        if (promptHash is null)
            return Failure(FetchOutcomeType.CapabilityUnavailable, RentalTermsTexts.PromptUnavailable.ToText());

        // The spend guard, when composed: at its limit the model is not called and the stage reports unavailable.
        var guard = services.GetService<IProcessingBudget>();
        BudgetReservation? held = null;
        BudgetReading? spend = null;
        using var patience = new CancellationTokenSource(services.GetRequiredService<IOptions<ScfdEngineOptions>>().Value.StepTimeout * MaxWaitShare,
            services.GetService<TimeProvider>() ?? TimeProvider.System);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, patience.Token);

        try
        {
            held = guard is null ? null : await guard.ReserveAsync(RentalTermsDefinition.UseCase, waiting.Token);
            spend = guard is null ? null : await guard.ReadAsync(waiting.Token);
        }
        catch (OperationCanceledException) when (waiting.IsCancellationRequested)
        {
            held?.Dispose();
            await input.Trace.RunOperationAsync("call-model", () => Task.FromResult(0),
                _ => new(StepOperationStatus.Skipped, Input: 0, Output: 0, Message: RentalTermsTexts.NoRoomInTime.ToText()));

            // The model was not asked, so the reading takes its turn again instead of failing.
            return new(new StepResult
            {
                OutcomeType = FetchOutcomeType.FetchTimeout, Message = RentalTermsTexts.NoRoomInTime.ToText(), IsDeferred = true,
                RetryAfter = PostgresProcessingRepository.RetryDelay,
            });
        }

        using var reservation = held;

        if (spend is not null && reservation is null)
        {
            LocalizableText exhausted = RentalTermsTexts.BudgetExhausted.ToText([("refusal", LocalizableText.Of(spend.Refusal()))]);
            await input.Trace.RunOperationAsync("call-model", () => Task.FromResult(0),
                _ => new(StepOperationStatus.Failed, Input: 0, Output: 0, Message: exhausted));

            return Failure(FetchOutcomeType.CapabilityUnavailable, exhausted);
        }

        bool truncated = input.Text.Length > MaxInputLength;
        string description = TextExtensions.Cut(input.Text, MaxInputLength);
        var runner = services.GetRequiredService<IAiRunner>();
        var response = await input.Trace.RunOperationAsync("call-model", () => runner.RunAsync(new()
        {
            UseCase = RentalTermsDefinition.UseCase,
            Subject = $"scfd:capture:{input.CaptureId:D}",
            Version = version,
            Models = spend?.Routes([route]) ?? [route],
            Variables = new Dictionary<string, string?> { ["description"] = description },
            // The shared cache only validates schema. Store and reuse the evidence-checked result in SCFD.
            Fresh = true,
        }, cancellationToken), DescribeCall);

        if (response is not Result<AiRunModel>.Success { Value: var run })
            return Failure(FetchOutcomeType.CapabilityUnavailable, RentalTermsTexts.PinnedModelUnavailable.ToText(), canRetry: false);

        reservation?.Settle(run.CostMicroUsd);
        if (run.Outcome != AiOutcome.Succeeded)
            return Failure(FailedOutcome(run), CallFailure(run), run, canRetry: false);

        var validated = await input.Trace.RunOperationAsync("validate-result", () => Task.FromResult(
            IsPinned(run, route, version, promptHash)
                ? RentalTermEvidence.Parse(run.Output, input.Text, description.Length)
                : (null, RentalTermsTexts.InferenceUnpinned.ToText())),
            result => result.Item1 is null ? new(StepOperationStatus.Failed, Input: 1, Message: result.Item2)
                : new(Input: 1, Output: 1));

        return validated.Item1 is { } answer
            ? Complete(input, answer, truncated, run)
            : Failure(FetchOutcomeType.UnexpectedContent, validated.Item2!, run, canRetry: false);
    }

    private AppError? ValidateInput(CaptureProcessInput input)
    {
        if (!input.ContentSource.IsAiAllowed)
            return EngineErrorTexts.ModelProcessingOff.ToError(AppErrorType.Forbidden);
        if (!CanServe(input.ContentSource) || IsExplicitNonRental(input))
            return RentalTermsTexts.RentalReadingRequired.ToError(AppErrorType.Validation);

        return ConfigurationError(input.Model, input.PromptVersion);
    }

    private AppError? ConfigurationError(string? route, int? version)
    {
        if (version is not > 0)
            return RentalTermsTexts.PromptVersionRequired.ToError(AppErrorType.Validation);
        if (!IsModelReference(route))
            return RentalTermsTexts.ModelRouteMalformed.ToError(AppErrorType.Validation);
        if (!options.Value.Models.Contains(route!, StringComparer.Ordinal))
            return RentalTermsTexts.ModelRouteNotConfigured.ToError(AppErrorType.Validation);

        return services.GetService<IAiRunner>() is null || services.GetService<IPromptsBroker>() is null
            ? RentalTermsTexts.RunnerUnavailable.ToError(AppErrorType.Conflict)
            : null;
    }

    private async Task<string?> ResolvePromptHashAsync(
        string route,
        int version,
        CancellationToken cancellationToken)
    {
        var prompts = services.GetRequiredService<IPromptsBroker>();

        if (await prompts.GetUseCaseAsync(RentalTermsDefinition.UseCase, cancellationToken) is not
                Result<UseCaseModel>.Success { Value: { PromptMode: PromptMode.Versioned, KeepOutputs: false } useCase }
            || !IsSchemaMatch(useCase.OutputSchema))
            return null;

        int separator = route.IndexOf('/');

        if (await prompts.ResolveAsync(RentalTermsDefinition.UseCase, route[(separator + 1)..], version,
                cancellationToken: cancellationToken) is Result<PromptModel>.Success { Value: var prompt }
            && prompt.Version == version && prompt.UseCase == RentalTermsDefinition.UseCase
            && !string.IsNullOrWhiteSpace(prompt.ContentHash))
            return prompt.ContentHash;

        return null;
    }

    private static bool IsSchemaMatch(string? schema)
    {
        if (string.IsNullOrWhiteSpace(schema))
            return false;

        try
        {
            return JsonNode.DeepEquals(JsonNode.Parse(schema), JsonNode.Parse(RentalTermsDefinition.OutputSchema));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsModelReference(string? route)
    {
        if (string.IsNullOrEmpty(route) || route.Any(char.IsWhiteSpace))
            return false;

        int separator = route.IndexOf('/');
        return separator > 0 && separator < route.Length - 1;
    }

    private static bool IsExplicitNonRental(CaptureProcessInput input)
    {
        if (!input.Extras.TryGetValue("listing", out var raw) || ListingProjection.Read(raw) is not { } listing)
            return false;

        return listing.Offers.Any(offer => offer.TransactionType is not null)
            && listing.Offers.All(offer => offer.TransactionType != ListingTransactionType.Rent);
    }

    private static bool IsPinned(
        AiRunModel run,
        string route,
        int version,
        string promptHash) =>
        run.Attempts is { Count: > 0 }
        && run.Attempts.All(attempt => attempt.UseCase == RentalTermsDefinition.UseCase && attempt.PromptVersion == version
            && attempt.PromptHash == promptHash
            && string.Equals(route, $"{attempt.Provider}/{attempt.Model}", StringComparison.Ordinal))
        && run.Final.Outcome == AiOutcome.Succeeded;

    private static StepOperationResult DescribeCall(Result<AiRunModel> result) =>
        result is Result<AiRunModel>.Success { Value: var run }
            ? run.Outcome == AiOutcome.Succeeded ? new(Input: 1, Output: 1)
                : new(StepOperationStatus.Failed, Input: 1, Output: 0, Message: CallFailure(run))
            : new(StepOperationStatus.Failed, Input: 1, Output: 0, Message: RentalTermsTexts.PinnedModelUnavailable.ToText());

    private static LocalizableText CallFailure(AiRunModel run) => (run.Outcome switch
    {
        AiOutcome.SchemaInvalid => RentalTermsTexts.AnswerOffSchema,
        AiOutcome.Refused => RentalTermsTexts.ProviderRefused,
        _ => run.Attempts.LastOrDefault()?.ErrorKind switch
        {
            AiErrorKind.NotConfigured or AiErrorKind.Unauthorized => RentalTermsTexts.ProviderUnavailable,
            AiErrorKind.RateLimited => RentalTermsTexts.ProviderRateLimited,
            AiErrorKind.Timeout => RentalTermsTexts.ProviderTimedOut,
            _ => RentalTermsTexts.ProviderFailed,
        },
    }).ToText();

    private static FetchOutcomeType FailedOutcome(AiRunModel run) => run.Outcome switch
    {
        AiOutcome.SchemaInvalid => FetchOutcomeType.UnexpectedContent,
        _ => run.Attempts.LastOrDefault()?.ErrorKind switch
        {
            AiErrorKind.NotConfigured or AiErrorKind.Unauthorized => FetchOutcomeType.CapabilityUnavailable,
            AiErrorKind.Timeout => FetchOutcomeType.FetchTimeout,
            _ => FetchOutcomeType.ProviderFailed,
        },
    };

    private static CaptureProcessResult Failure(
        FetchOutcomeType outcome,
        LocalizableText message,
        AiRunModel? run = null,
        bool canRetry = true)
    {
        if (run?.Attempts.LastOrDefault()?.Id is { } inferenceId && inferenceId != Guid.Empty)
            message = RentalTermsTexts.WithInference.ToText([("reason", message), ("inference", inferenceId)]);

        return new(new StepResult { OutcomeType = outcome, Message = message, ResourceUsage = ResourceUsage(run) }, CanRetry: canRetry);
    }

    private CaptureProcessResult Complete(
        CaptureProcessInput input,
        RentalTermsAnswer answer,
        bool truncated,
        AiRunModel? run)
    {
        var payload = new StoredResult(
            Key,
            [
                Field("deposit", "Deposit", answer.Deposit),
                Field("minimumStay", "Minimum stay", answer.MinimumStay),
                Field("advanceRent", "Advance rent", answer.AdvanceRent),
                Field("utilities", "Utilities", answer.Utilities),
            ],
            input.Model,
            input.PromptVersion,
            DescriptionHash(input.Text ?? string.Empty),
            truncated,
            run?.FromCache ?? false,
            run?.Attempts.Select(attempt => new StoredInference(
                attempt.Id, attempt.AtUtc, attempt.PromptVersion, attempt.PromptHash, attempt.Provider, attempt.Model,
                attempt.InputHash, attempt.Attempt, attempt.InputTokens, attempt.OutputTokens, attempt.CacheReadTokens,
                attempt.CacheWriteTokens, attempt.ReasoningTokens, attempt.CostMicroUsd, attempt.Priced, attempt.LatencyMs,
                attempt.Outcome, attempt.ErrorKind)).ToArray() ?? []);
        return new(new StepResult { OutcomeType = FetchOutcomeType.Ok, ResourceUsage = ResourceUsage(run) },
            JsonSerializer.SerializeToElement(payload, RentalTermsDefinition.Wire));
    }

    /// <summary>Names the saved description a result answers: the lowercase hex SHA-256 of its UTF-8 text.</summary>
    internal static string DescriptionHash(string description) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(description)));

    // The stored payload as it was, marked as not freshly answered; the step reports no spend.
    private static CaptureProcessResult Reused(JsonElement stored)
    {
        var payload = JsonNode.Parse(stored.GetRawText())!.AsObject();
        payload["isFromCache"] = true;

        return new(new StepResult { OutcomeType = FetchOutcomeType.Ok, ResourceUsage = ResourceUsage(null) }, JsonSerializer.SerializeToElement(payload));
    }

    private static FetchResourceUsage ResourceUsage(AiRunModel? run) => new()
    {
        EstimatedUsd = run is { FromCache: false } ? run.CostMicroUsd / 1_000_000m : 0,
    };

    private static FieldResult Field<T>(
        string key,
        string label,
        RentalTerm<T> term) where T : class =>
        new(key, label, term.Status, term.Claims.Select(claim => new ClaimResult(claim.Evidence,
            claim.Value is null ? null : JsonSerializer.SerializeToElement(claim.Value, RentalTermsDefinition.Wire))).ToArray());

    // The document processing_results.result holds: a member renamed here needs a migration of the stored rows.
    private sealed record StoredResult(
        string Schema,
        IReadOnlyList<FieldResult> Fields,
        string? ModelRoute,
        int? PromptVersion,
        string DescriptionHash,
        bool IsInputTruncated,
        bool IsFromCache,
        IReadOnlyList<StoredInference> Inferences);
    private sealed record FieldResult(
        string Key,
        string Label,
        RentalTermStatus Status,
        IReadOnlyList<ClaimResult> Claims);
    private sealed record ClaimResult(string Evidence, JsonElement? Value);
    private sealed record StoredInference(
        Guid Id,
        DateTimeOffset AtUtc,
        int PromptVersion,
        string PromptHash,
        string Provider,
        string Model,
        string InputHash,
        int Attempt,
        long InputTokens,
        long OutputTokens,
        long CacheReadTokens,
        long CacheWriteTokens,
        long ReasoningTokens,
        long CostMicroUsd,
        bool IsPriced,
        long LatencyMs,
        AiOutcome Outcome,
        AiErrorKind? ErrorKind);
}
