using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Integrations.Instagram;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Applies SCFD publisher policy and translates the reusable provider client into pipeline outcomes.</summary>
public sealed class InstagramMediaBroker(IInstagramClient client, IOptions<InstagramOptions> configuration) : IInstagramMediaBroker
{
    private static readonly TimeSpan QuotaPause = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RateLimitPause = TimeSpan.FromMinutes(15);

    /// <inheritdoc />
    public Task<InstagramMediaPage> ReadAsync(
        string username,
        int pageSize = 25,
        string? after = null,
        CancellationToken cancellationToken = default)
    {
        return ReadAsync(username, pageSize, after, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<InstagramMediaPage> ReadTracedAsync(
        string username,
        int pageSize,
        string? after,
        IStepContext context,
        CancellationToken cancellationToken)
    {
        return ReadAsync(username, pageSize, after, context, cancellationToken);
    }

    private async Task<InstagramMediaPage> ReadAsync(
        string username,
        int pageSize,
        string? after,
        IStepContext? context,
        CancellationToken cancellationToken)
    {
        Task<T> Trace<T>(
            string key,
            Func<Task<T>> execute,
            Func<T, StepOperationResult>? describe = null)
        {
            return context?.RunOperationAsync(key, execute, describe) ?? execute();
        }

        cancellationToken.ThrowIfCancellationRequested();

        InstagramOptions options = configuration.Value;
        InstagramMediaPage? rejected = await Trace("prepare-authentication", () => Task.FromResult(
            !InstagramConfiguration.IsValid(options)
                ? new InstagramMediaPage
                {
                    OutcomeType = FetchOutcomeType.CapabilityUnavailable,
                    Message = InstagramTexts.NotConfigured.ToText(),
                }
                : null),
            result => result is null ? new(Message: InstagramTexts.CredentialsAvailable.ToText())
                : new(StepOperationStatus.Failed, Message: result.Message));

        if (rejected is not null)
            return rejected;
        if (InstagramPublishers.Normalize([username]).Count != 1 || pageSize is < 1 or > 50)
            return new() { OutcomeType = FetchOutcomeType.NotApproved, Message = InstagramTexts.RequestInvalid.ToText() };

        var (response, appUsage) = await Trace("fetch", () => InstagramQuotaHandler.MeasureAsync(() => client.GetBusinessDiscoveryMediaAsync(new()
        {
            ProfessionalAccountId = options.ProfessionalAccountId, ApiVersion = options.ApiVersion,
            Username = username, PageSize = pageSize, After = after,
        }, cancellationToken)), sample => sample.Result.Match(
            success => new StepOperationResult(Input: checked((int)success.Diagnostics.Requests), Output: success.Media.Count,
                HttpStatus: success.Diagnostics.HttpStatus, Message: sample.AppUsagePercent >= InstagramCollectionLimits.QuotaPausePercent
                    ? InstagramTexts.QuotaPaused.ToText([("percent", sample.AppUsagePercent)]) : null),
            failure => new StepOperationResult(StepOperationStatus.Failed, Input: checked((int)failure.Diagnostics.Requests),
                HttpStatus: failure.Diagnostics.HttpStatus, Message: failure.Diagnostics.ProviderCode is int code
                    ? InstagramTexts.MetaErrorCode.ToText([("message", failure.Message), ("code", code)]) : failure.Message)));

        return await Trace("map-response", () => Task.FromResult(response.Match(
            success => FromDiagnostics(success.Diagnostics) with
            {
                OutcomeType = FetchOutcomeType.Ok, Media = success.Media, After = success.After,
                RetryAfter = appUsage >= InstagramCollectionLimits.QuotaPausePercent && success.Diagnostics.RetryAfter.GetValueOrDefault() < QuotaPause
                    ? QuotaPause : success.Diagnostics.RetryAfter,
            },
            failure => FromDiagnostics(failure.Diagnostics) with
            {
                OutcomeType = Map(failure.Kind), Message = failure.Message,
                RetryAfter = failure.Kind == InstagramFailureKind.RateLimited && failure.Diagnostics.RetryAfter.GetValueOrDefault() <= TimeSpan.Zero
                    ? RateLimitPause : failure.Diagnostics.RetryAfter,
            })),
            result => new(result.OutcomeType == FetchOutcomeType.Ok ? StepOperationStatus.Completed : StepOperationStatus.Failed,
                Input: 1, Output: result.Media.Count, Message: result.OutcomeType.ToString()));
    }

    private static InstagramMediaPage FromDiagnostics(InstagramRequestDiagnostics diagnostics)
    {
        return new()
        {
            OutcomeType = FetchOutcomeType.Ok, RequestUrl = diagnostics.RequestUrl, HttpStatus = diagnostics.HttpStatus,
            ResourceUsage = new() { Requests = diagnostics.Requests, Bytes = diagnostics.Bytes }, RetryAfter = diagnostics.RetryAfter,
        };
    }

    private static FetchOutcomeType Map(InstagramFailureKind kind)
    {
        return kind switch
        {
            InstagramFailureKind.CredentialsMissing => FetchOutcomeType.CapabilityUnavailable,
            InstagramFailureKind.LoginRequired => FetchOutcomeType.LoginRequired,
            InstagramFailureKind.Restricted => FetchOutcomeType.Restricted,
            InstagramFailureKind.RateLimited => FetchOutcomeType.RateLimited,
            InstagramFailureKind.InvalidRedirect => FetchOutcomeType.InvalidRedirect,
            InstagramFailureKind.ResponseTooLarge => FetchOutcomeType.ResponseTooLarge,
            InstagramFailureKind.InvalidRequest or InstagramFailureKind.UnexpectedContent => FetchOutcomeType.UnexpectedContent,
            InstagramFailureKind.HttpError => FetchOutcomeType.HttpError,
            InstagramFailureKind.ProviderFailed => FetchOutcomeType.ProviderFailed,
            InstagramFailureKind.NetworkError => FetchOutcomeType.NetworkError,
            InstagramFailureKind.Timeout => FetchOutcomeType.FetchTimeout,
            _ => FetchOutcomeType.ProviderFailed,
        };
    }
}
