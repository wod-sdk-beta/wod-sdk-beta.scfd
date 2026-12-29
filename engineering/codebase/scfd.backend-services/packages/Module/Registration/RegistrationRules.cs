using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Normalizes and validates registration requests — the registry's pure rules, with no store access.</summary>
/// <remarks>Each rule returns the first problem's error, or null; normalizers return the stored form.</remarks>
internal static partial class RegistrationRules
{
    internal const string SchedulePathConflict = PipelineScheduleRules.PathConflictMessage;


    /// <summary>Normalizes a tenant slug: trimmed, lowercased, letters, digits and inner hyphens.</summary>
    public static (string? Slug, AppError? Error) NormalizeSlug(string? slug)
    {
        var value = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        return value.Length is > 0 and <= RegistrationConstants.MaxSlugLength && SlugRegex().IsMatch(value)
            ? (value, null)
            : (null, RegistrationErrors.Invalid(
                $"The slug must be 1–{RegistrationConstants.MaxSlugLength} lowercase letters, digits and inner hyphens."));
    }

    /// <summary>Normalizes a display name: trimmed, non-blank, within <paramref name="maxLength"/>.</summary>
    public static (string? Name, AppError? Error) NormalizeName(string? name, int maxLength = RegistrationConstants.MaxNameLength)
    {
        var value = name?.Trim() ?? string.Empty;
        return value.Length is > 0 && value.Length <= maxLength
            ? (value, null)
            : (null, RegistrationErrors.Invalid($"The name must be 1–{maxLength} characters."));
    }

    /// <summary>Validates an API key request against the clock: a name, tenant scopes only, a future expiry.</summary>
    public static AppError? ValidateApiKeyIssue(ApiKeyIssue issue, DateTimeOffset now)
    {
        if (NormalizeName(issue.Name, ApiKeyConstants.MaxNameLength).Error is { } nameError)
            return nameError;
        if (issue.Scopes is not { Count: > 0 })
            return RegistrationErrors.Invalid("An API key must grant at least one scope.");

        foreach (var scope in issue.Scopes)
        {
            if (ScfdScopeConstants.OperatorScopes.Contains(scope))
                return RegistrationErrors.Invalid($"The scope '{scope}' belongs to the operator key and is never issued to a tenant.");
            if (!ScfdScopeConstants.TenantScopes.Contains(scope))
                return RegistrationErrors.Invalid($"The scope '{scope}' is not an SCFD scope.");
        }

        return issue.ExpiresAtUtc is { } expires && expires <= now
            ? RegistrationErrors.Invalid("An API key must expire in the future.")
            : null;
    }

    /// <summary>Validates a pipeline's display name, schedules, step overrides and limits.</summary>
    public static AppError? ValidatePipeline(PipelineDeclaration declaration, DateTimeOffset now, Func<string, bool>? hasProcessor = null,
        IReadOnlySet<WorkType>? disabledStages = null)
    {
        if (declaration.Name is { } name && NormalizeName(name, PipelineConstants.MaxNameLength).Error is { } nameError)
            return nameError;

        return ValidateSchedules(declaration.Schedules, now, hasProcessor, disabledStages)
            ?? ValidateStepOverrides(declaration.Steps) ?? ValidateLimits(declaration.Limits);
    }

    /// <summary>Validates schedule rows: kinds, one row per kind, mode specs, a known zone and a first slot.</summary>
    public static AppError? ValidateSchedules(IReadOnlyList<ScheduleDeclaration> schedules, DateTimeOffset now,
        Func<string, bool>? hasProcessor = null, IReadOnlySet<WorkType>? disabledStages = null) =>
        PipelineScheduleRules.Validate(schedules, hasProcessor ?? (_ => false), text => CronExpressions.TryParse(text, out _),
            schedule => ValidateFirstSlot(schedule, now), disabledStages);

    /// <summary>Validates step overrides: keys and lanes, non-negative caps.</summary>
    public static AppError? ValidateStepOverrides(IReadOnlyDictionary<string, StepOverride> steps)
    {
        foreach (var (stepKey, step) in steps)
        {
            if (!IsKey(stepKey))
                return RegistrationErrors.Invalid($"The step key '{stepKey}' must match {StepConstants.KeyPattern}.");
            if (ValidateStep(stepKey, step.Lane, step.MaxUsdPerMonth) is { } stepError)
                return stepError;
        }

        return null;
    }

    /// <summary>Validates per-run limits: the filtered caps and positive budgets.</summary>
    public static AppError? ValidateLimits(PipelineLimits limits)
    {
        if (limits.PageSize is < 1 or > 1000)
            return RegistrationErrors.Invalid("PageSize must be 1–1000.");
        if (limits.MaxPages is { } pages && pages is < 1 or > PipelineConstants.MaxPagesCap)
            return RegistrationErrors.Invalid($"MaxPages must be 1–{PipelineConstants.MaxPagesCap}.");
        if (limits.MaxItems is { } items && items is < 1 or > PipelineConstants.MaxItemsCap)
            return RegistrationErrors.Invalid($"MaxItems must be 1–{PipelineConstants.MaxItemsCap}.");

        return limits.MaxRequests is <= 0 || limits.MaxBytes is <= 0 || limits.MaxProbes is <= 0
               || (limits.MaxDuration is { } duration && duration <= TimeSpan.Zero)
            ? RegistrationErrors.Invalid("Run budgets must be positive.")
            : null;
    }

    /// <summary>Merges an update's limits into the stored ones; each stated value replaces the stored one.</summary>
    /// <param name="stored">The pipeline's limits.</param>
    /// <param name="update">The limits the update states; null keeps every stored value.</param>
    public static (PipelineLimits Limits, AppError? Error) MergeLimits(PipelineLimits stored, PipelineLimits? update)
    {
        if (update is null)
            return (stored, null);
        if (update.MaxPages is { } pages && pages is < 1 or > PipelineConstants.MaxPagesOnUpdate)
            return (stored, RegistrationErrors.Invalid($"MaxPages must be 1–{PipelineConstants.MaxPagesOnUpdate}."));

        var merged = stored with
        {
            PageSize = update.PageSize ?? stored.PageSize,
            MaxPages = update.MaxPages ?? stored.MaxPages,
            MaxItems = update.MaxItems ?? stored.MaxItems,
            MaxRequests = update.MaxRequests ?? stored.MaxRequests,
            MaxBytes = update.MaxBytes ?? stored.MaxBytes,
            MaxDuration = update.MaxDuration ?? stored.MaxDuration,
            MaxProbes = update.MaxProbes ?? stored.MaxProbes,
        };
        return ValidateLimits(merged) is { } error ? (stored, error) : (merged, null);
    }

    /// <summary>Builds the canonical scope key; <c>*</c> stands for the whole source.</summary>
    public static (string? ScopeKey, AppError? Error) CanonicalScopeKey(PipelineScope? scope)
    {
        var url = scope?.Url?.Trim();
        var parameters = scope?.Parameters ?? new Dictionary<string, string>();

        if (scope?.IsRestrictedToPath == true && string.IsNullOrEmpty(url))
            return (null, RegistrationErrors.Invalid("A path-restricted scope needs a starting URL."));
        if (string.IsNullOrEmpty(url) && parameters.Count == 0)
            return (PipelineConstants.WholeScopeKey, null);

        var parts = new List<string>();
        if (!string.IsNullOrEmpty(url))
        {
            if (NormalizeScopeUrl(url) is not { } normalizedUrl)
                return (null, RegistrationErrors.Invalid("A pipeline's scope URL must be an absolute http(s) URL."));

            parts.Add("url=" + Uri.EscapeDataString(normalizedUrl));
        }

        foreach (var (name, value) in parameters.OrderBy(pair => pair.Key.Trim(), StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(name))
                return (null, RegistrationErrors.Invalid("A pipeline's scope parameter needs a name."));

            parts.Add(Uri.EscapeDataString(name.Trim()) + "=" + Uri.EscapeDataString(value?.Trim() ?? string.Empty));
        }

        var key = (scope?.IsRestrictedToPath == true ? "path:" : string.Empty) + string.Join('&', parts);
        return key.Length <= PipelineConstants.MaxScopeKeyLength
            ? (key, null)
            : (null, RegistrationErrors.Invalid($"A pipeline's scope must stay within {PipelineConstants.MaxScopeKeyLength} characters."));
    }

    /// <summary>Trims a scope's parameters; refuses the name url and a name stated twice.</summary>
    public static (PipelineScope? Scope, AppError? Error) NormalizeScope(PipelineScope scope)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in scope.Parameters ?? new Dictionary<string, string>())
        {
            var trimmed = name.Trim();
            // The scope key writes the URL under this name.
            if (trimmed == "url")
                return (null, RegistrationErrors.Invalid("A scope parameter cannot be named url; state the address as the scope's URL."));
            if (!parameters.TryAdd(trimmed, value?.Trim() ?? string.Empty))
                return (null, RegistrationErrors.Invalid($"A pipeline's scope states the parameter '{trimmed}' twice."));
        }

        return (scope with { Parameters = parameters }, null);
    }

    /// <summary>Whether two scopes state the same URL, restriction and parameters, trimmed.</summary>
    public static bool IsSameScope(PipelineScope stored, PipelineScope stated)
    {
        static IEnumerable<(string, string)> Parameters(PipelineScope scope) => (scope.Parameters ?? new Dictionary<string, string>())
            .Select(pair => (Name: pair.Key.Trim(), Value: pair.Value?.Trim() ?? string.Empty))
            .OrderBy(pair => pair.Name, StringComparer.Ordinal).ThenBy(pair => pair.Value, StringComparer.Ordinal);

        return (stored.Url?.Trim() ?? string.Empty) == (stated.Url?.Trim() ?? string.Empty)
            && stored.IsRestrictedToPath == stated.IsRestrictedToPath
            && Parameters(stored).SequenceEqual(Parameters(stated));
    }

    /// <summary>Normalizes a scope URL: lowercase host, no default port or fragment, sorted query.</summary>
    private static string? NormalizeScopeUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        var query = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .OrderBy(pair => pair, StringComparer.Ordinal);
        var builder = new StringBuilder()
            .Append(uri.Scheme).Append("://").Append(uri.IdnHost.ToLowerInvariant());
        if (!uri.IsDefaultPort)
            builder.Append(':').Append(uri.Port.ToString(CultureInfo.InvariantCulture));
        builder.Append(uri.AbsolutePath);
        var sortedQuery = string.Join('&', query);
        if (sortedQuery.Length > 0)
            builder.Append('?').Append(sortedQuery);

        return builder.ToString();
    }

    /// <summary>Validates one step's lane and monthly cap.</summary>
    private static AppError? ValidateStep(string stepKey, string? lane, decimal? maxUsdPerMonth)
    {
        if (lane is not null && !IsKey(lane))
            return RegistrationErrors.Invalid($"The lane of step '{stepKey}' must match {StepConstants.KeyPattern}.");

        return maxUsdPerMonth is < 0 ? RegistrationErrors.Invalid($"The step '{stepKey}' has a negative monthly cap.") : null;
    }

    private static bool IsKey(string value) => StepKeyRegex().IsMatch(value);

    /// <summary>Refuses a non-manual row for which the scheduler can compute no first slot.</summary>
    private static AppError? ValidateFirstSlot(ScheduleDeclaration schedule, DateTimeOffset now)
    {
        if (schedule.ModeType == ScheduleModeType.Manual)
            return null;

        // A disabled row is checked as if enabled, so enabling it later cannot leave it with no slot.
        var model = new ScheduleModel
        {
            Id = Guid.Empty, Type = schedule.Type, ModeType = schedule.ModeType, Every = schedule.Every, MaxEvery = schedule.MaxEvery,
            Cron = schedule.Cron, TimeZone = schedule.TimeZone, Window = schedule.Window, IsEnabled = true, Stage = schedule.Stage,
        };

        return ScheduleCalculator.Next(model, now, first: true) is null
            ? RegistrationErrors.Invalid(schedule.Window is null
                ? $"The {ScheduleKindName(schedule.Type)} schedule never falls due: its cron expression '{schedule.Cron}' names no time that occurs."
                : $"The {ScheduleKindName(schedule.Type)} schedule never falls due: its cron expression '{schedule.Cron}' names no time inside its daily window.")
            : null;
    }

    /// <summary>Names a schedule kind in messages: a stage by its full name, any other kind in lower case.</summary>
    internal static string ScheduleKindName(WorkType kind) => PipelineScheduleRules.KindName(kind);

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex SlugRegex();

    [GeneratedRegex(StepConstants.KeyPattern)]
    private static partial Regex StepKeyRegex();
}
