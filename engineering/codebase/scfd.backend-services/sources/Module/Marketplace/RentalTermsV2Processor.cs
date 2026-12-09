using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Produces reviewable rental terms from the description in a saved OLX capture.</summary>
internal sealed class RentalTermsV2Processor(IServiceProvider services, IOptions<RentalTermsOptions> options) : ICaptureProcessor
{
    private const int MaxInputLength = 12_000;
    private const string PromptUnavailableMessage = "The exact rental-terms prompt and schema are unavailable.";

    /// <inheritdoc />
    public string Key => RentalTermsDefinition.ProcessorKey;

    /// <inheritdoc />
    public string Label => "Rental terms with evidence";

    /// <inheritdoc />
    public bool IsAiRequired => true;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) =>
        PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle is "www.olx.uz" or "olx.uz";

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
            ? AppErrorFactory.Conflict(PromptUnavailableMessage)
            : null;
    }

    /// <inheritdoc />
    public async Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
    {
        var error = await input.Trace.RunOperationAsync("resolve-model",
            () => Task.FromResult(ValidateInput(input)),
            result => result is null ? new() : new(StepOperationStatus.Failed, Message: result.Message));

        if (error is not null)
            return Failure(FetchOutcomeType.CapabilityUnavailable, error.Message);

        if (string.IsNullOrWhiteSpace(input.Text))
            return await input.Trace.RunOperationAsync("call-model",
                () => Task.FromResult(Complete(input, RentalTermsAnswer.Empty, truncated: false, run: null)),
                _ => new(StepOperationStatus.Skipped, Input: 0, Message: "No saved description to process."));

        // A newer capture of the link whose description did not change (a price or photo edit) keeps the answer already checked
        // against that description under the same route and prompt, so the model is not paid again for it.
        if (await PostgresProcessingRepository.FindReusableAsync(services, input, Key, DescriptionHash(input.Text), cancellationToken) is { } stored)
            return await input.Trace.RunOperationAsync("call-model", () => Task.FromResult(Reused(stored)),
                _ => new(StepOperationStatus.Skipped, Input: 1, Output: 1,
                    Message: "Reused the answer to an earlier capture with the same description."));

        string route = input.Model!;
        int version = input.PromptVersion!.Value;
        string? promptHash = await input.Trace.RunOperationAsync("resolve-prompt",
            () => ResolvePromptHashAsync(route, version, cancellationToken),
            hash => hash is null ? new(StepOperationStatus.Failed, Message: PromptUnavailableMessage) : new());

        if (promptHash is null)
            return Failure(FetchOutcomeType.CapabilityUnavailable, PromptUnavailableMessage);

        // The spend guard (Scfd:Processing:Budget), when the host composes it: at its limit the model is not called, and
        // the stage reports its unavailable outcome so a later run retries once the window resets.
        var spend = services.GetService<IProcessingBudget>() is { } guard ? await guard.ReadAsync(cancellationToken) : null;

        if (spend is { Status: BudgetStatus.Hard })
        {
            string exhausted = $"{ProcessingBudgetConstants.ExhaustedReason}: {spend.RefusalMessage()}";
            await input.Trace.RunOperationAsync("call-model", () => Task.FromResult(0),
                _ => new(StepOperationStatus.Failed, Input: 0, Output: 0, Message: exhausted));

            return Failure(FetchOutcomeType.CapabilityUnavailable, exhausted);
        }

        bool truncated = input.Text.Length > MaxInputLength;
        int end = truncated && char.IsHighSurrogate(input.Text[MaxInputLength - 1]) ? MaxInputLength - 1 : MaxInputLength;
        string description = truncated ? input.Text[..end] : input.Text;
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
            return Failure(FetchOutcomeType.CapabilityUnavailable, "The pinned rental-terms prompt or model is unavailable.", canRetry: false);
        if (run.Outcome != AiOutcome.Succeeded)
            return Failure(FailedOutcome(run), CallFailure(run), run, canRetry: false);

        var validated = await input.Trace.RunOperationAsync("validate-result", () => Task.FromResult(
            IsPinned(run, route, version, promptHash)
                ? RentalTermEvidence.Parse(run.Output, input.Text, description.Length)
                : (null, "Inference metadata did not match the pinned prompt and route.")),
            result => result.Item1 is null ? new(StepOperationStatus.Failed, Input: 1, Message: result.Item2)
                : new(Input: 1, Output: 1));

        return validated.Item1 is { } answer
            ? Complete(input, answer, truncated, run)
            : Failure(FetchOutcomeType.UnexpectedContent, validated.Item2!, run, canRetry: false);
    }

    private AppError? ValidateInput(CaptureProcessInput input)
    {
        if (!input.PostSource.IsAiAllowed)
            return AppErrorFactory.Forbidden("Model processing is disabled for this source.");
        if (!CanServe(input.PostSource) || IsExplicitNonRental(input))
            return AppErrorFactory.Validation("The rental-terms processor requires an OLX rental reading.");

        return ConfigurationError(input.Model, input.PromptVersion);
    }

    private AppError? ConfigurationError(string? route, int? version)
    {
        if (version is not > 0)
            return AppErrorFactory.Validation("Set a positive rental-terms prompt version.");
        if (!IsModelReference(route))
            return AppErrorFactory.Validation("Use a rental-terms model route in provider/model format.");
        if (!options.Value.Models.Contains(route!, StringComparer.Ordinal))
            return AppErrorFactory.Validation("Select a configured rental-terms model route.");

        return services.GetService<IAiRunner>() is null || services.GetService<IPromptsBroker>() is null
            ? AppErrorFactory.Conflict("The shared AI runner or prompt registry is unavailable for rental terms.")
            : null;
    }

    private async Task<string?> ResolvePromptHashAsync(string route, int version, CancellationToken cancellationToken)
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

    private static bool IsPinned(AiRunModel run, string route, int version, string promptHash) =>
        run.Attempts is { Count: > 0 }
        && run.Attempts.All(attempt => attempt.UseCase == RentalTermsDefinition.UseCase && attempt.PromptVersion == version
            && attempt.PromptHash == promptHash
            && string.Equals(route, $"{attempt.Provider}/{attempt.Model}", StringComparison.Ordinal))
        && run.Final.Outcome == AiOutcome.Succeeded;

    private static StepOperationResult DescribeCall(Result<AiRunModel> result) =>
        result is Result<AiRunModel>.Success { Value: var run }
            ? run.Outcome == AiOutcome.Succeeded ? new(Input: 1, Output: 1)
                : new(StepOperationStatus.Failed, Input: 1, Output: 0, Message: CallFailure(run))
            : new(StepOperationStatus.Failed, Input: 1, Output: 0, Message: "The pinned rental-terms prompt or model is unavailable.");

    private static string CallFailure(AiRunModel run) => run.Outcome switch
    {
        AiOutcome.SchemaInvalid => "The model answer did not match the rental-terms schema.",
        AiOutcome.Refused => "The provider refused rental-terms processing.",
        _ => run.Attempts.LastOrDefault()?.ErrorKind switch
        {
            AiErrorKind.NotConfigured or AiErrorKind.Unauthorized => "The configured rental-terms provider is unavailable.",
            AiErrorKind.RateLimited => "The provider rate-limited rental-terms processing.",
            AiErrorKind.Timeout => "The rental-terms model request timed out.",
            _ => "The provider could not complete rental-terms processing.",
        },
    };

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

    private static CaptureProcessResult Failure(FetchOutcomeType outcome, string message, AiRunModel? run = null, bool canRetry = true)
    {
        if (run?.Attempts.LastOrDefault()?.Id is { } inferenceId && inferenceId != Guid.Empty)
            message += $" AI inference {inferenceId:D}.";

        return new(new StepResult { OutcomeType = outcome, Message = message, ResourceUsage = ResourceUsage(run) }, CanRetry: canRetry);
    }

    private CaptureProcessResult Complete(CaptureProcessInput input, RentalTermsAnswer answer, bool truncated, AiRunModel? run)
    {
        var payload = new
        {
            schema = Key,
            fields = new[]
            {
                Field("deposit", "Deposit", answer.Deposit),
                Field("minimumStay", "Minimum stay", answer.MinimumStay),
                Field("advanceRent", "Advance rent", answer.AdvanceRent),
                Field("utilities", "Utilities", answer.Utilities),
            },
            modelRoute = input.Model,
            promptVersion = input.PromptVersion,
            descriptionHash = DescriptionHash(input.Text ?? string.Empty),
            isInputTruncated = truncated,
            isFromCache = run?.FromCache ?? false,
            inferences = run?.Attempts.Select(attempt => new
            {
                attempt.Id, attempt.AtUtc, attempt.PromptVersion, attempt.PromptHash, attempt.Provider, attempt.Model,
                attempt.InputHash, attempt.Attempt, attempt.InputTokens, attempt.OutputTokens, attempt.CacheReadTokens,
                attempt.CacheWriteTokens, attempt.ReasoningTokens, attempt.CostMicroUsd, IsPriced = attempt.Priced, attempt.LatencyMs,
                attempt.Outcome, attempt.ErrorKind,
            }).ToArray() ?? [],
        };
        return new(new StepResult { OutcomeType = FetchOutcomeType.Ok, ResourceUsage = ResourceUsage(run) },
            JsonSerializer.SerializeToElement(payload, RentalTermsDefinition.Wire));
    }

    /// <summary>Names the saved description a result answers: the lowercase hex SHA-256 of its UTF-8 text, the whole text and
    /// not only the part sent to the model, as the evidence check reads both.</summary>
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

    private static FieldResult Field<T>(string key, string label, RentalTerm<T> term) where T : class =>
        new(key, label, term.Status, term.Claims.Select(claim => new ClaimResult(claim.Evidence,
            claim.Value is null ? null : JsonSerializer.SerializeToElement(claim.Value, RentalTermsDefinition.Wire))).ToArray());

    private sealed record FieldResult(string Key, string Label, RentalTermStatus Status, IReadOnlyList<ClaimResult> Claims);
    private sealed record ClaimResult(string Evidence, JsonElement? Value);
}
