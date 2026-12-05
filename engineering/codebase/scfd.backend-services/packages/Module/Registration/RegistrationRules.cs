using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Cronos;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Normalizes and validates registration requests — the registry's pure rules, with no store access.</summary>
/// <remarks>Each rule returns the error for the first problem it finds, or null; normalizers return the stored form.</remarks>
internal static partial class RegistrationRules
{
    internal const string SchedulePathConflict = "A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.";

    private static readonly IdnMapping Idn = new();

    /// <summary>Lists the families whose handle is a host.</summary>
    private static readonly HashSet<PostSourceFamily> WebFamilies =
    [
        PostSourceFamily.Page, PostSourceFamily.Structured, PostSourceFamily.Site, PostSourceFamily.Render, PostSourceFamily.Api,
        PostSourceFamily.Feed, PostSourceFamily.Link, PostSourceFamily.Listing,
    ];

    /// <summary>Normalizes a tenant slug: trimmed, lowercased, letters, digits and inner hyphens.</summary>
    public static (string? Slug, AppError? Error) NormalizeSlug(string? slug)
    {
        var value = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        return value.Length is > 0 and <= RegistrationConstants.MaxSlugLength && SlugPattern().IsMatch(value)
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

    /// <summary>Normalizes a source handle by family: a host for web families, <c>tg:{username}</c> for Telegram, a
    /// lowercased handle otherwise.</summary>
    public static (string? Handle, AppError? Error) NormalizeHandle(PostSourceFamily family, string? handle)
    {
        var value = handle?.Trim() ?? string.Empty;

        if (value.Length == 0)
            return (null, RegistrationErrors.Invalid("A source needs a handle."));

        var normalized = family switch
        {
            _ when WebFamilies.Contains(family) => NormalizeHost(value),
            PostSourceFamily.Telegram => NormalizeTelegram(value),
            _ => NormalizePlain(value),
        };

        return normalized is { Length: > 0 and <= PostSourceConstants.MaxHandleLength }
            ? (normalized, null)
            : (null, RegistrationErrors.Invalid(family == PostSourceFamily.Telegram
                ? "A Telegram handle is a public username: 4–32 letters, digits and underscores."
                : WebFamilies.Contains(family)
                    ? "A web source's handle is a host name, such as mstar.uz."
                    : "A source's handle must hold no whitespace."));
    }

    /// <summary>Validates the source fields beyond its handle.</summary>
    public static AppError? ValidatePostSource(PostSourceRegistration registration)
    {
        if (registration.Authority is < 0 or > 100)
            return RegistrationErrors.Invalid("A source's authority must be 0–100.");
        if (!PostSourceConstants.RetentionClasses.Contains(registration.RetentionClass))
            return RegistrationErrors.Invalid($"The retention class '{registration.RetentionClass}' is not seeded.");
        if (registration.CheckPolicy is { } checkPolicy && !PostSourceConstants.CheckPolicies.Contains(checkPolicy))
            return RegistrationErrors.Invalid($"The check policy '{checkPolicy}' is not seeded.");
        if (!Enum.IsDefined(registration.ModelProcessing))
            return RegistrationErrors.Invalid("Model processing is off, manual or auto.");

        return registration.CapabilityPolicy is { } policy ? ValidateCapabilityPolicy(policy) : null;
    }

    /// <summary>Validates a capability policy: step keys and lanes, non-negative caps.</summary>
    public static AppError? ValidateCapabilityPolicy(CapabilityPolicy policy)
    {
        if (policy.Defaults is { } defaults && ValidateStep("defaults", defaults.Lane, defaults.MaxUsdPerMonth) is { } defaultsError)
            return defaultsError;

        foreach (var (stepKey, step) in policy.Steps)
        {
            if (!IsKey(stepKey))
                return RegistrationErrors.Invalid($"The step key '{stepKey}' must match {StepConstants.KeyPattern}.");
            if (ValidateStep(stepKey, step.Lane, step.MaxUsdPerMonth) is { } stepError)
                return stepError;
        }

        return policy.MonthUsd is < 0 ? RegistrationErrors.Invalid("A monthly cap must not be negative.") : null;
    }

    /// <summary>Validates a pipeline's display name, schedules, step overrides and limits; a schedule's first slot is computed
    /// from <c>now</c>, the system clock when null.</summary>
    public static AppError? ValidatePipeline(PipelineDeclaration declaration, Func<string, bool>? hasProcessor = null,
        IReadOnlySet<WorkKind>? disabledStages = null, DateTimeOffset? now = null)
    {
        if (declaration.Name is { } name && NormalizeName(name, PipelineConstants.MaxNameLength).Error is { } nameError)
            return nameError;

        return ValidateSchedules(declaration.Schedules, hasProcessor, disabledStages, now)
            ?? ValidateStepOverrides(declaration.Steps) ?? ValidateLimits(declaration.Limits);
    }

    /// <summary>Validates schedule rows: schedulable kinds, one row per kind, the spec each mode needs, a known zone, and a
    /// first slot for every row that is not manual, computed from <c>now</c>, the system clock when null.</summary>
    public static AppError? ValidateSchedules(IReadOnlyList<ScheduleDeclaration> schedules,
        Func<string, bool>? hasProcessor = null, IReadOnlySet<WorkKind>? disabledStages = null, DateTimeOffset? now = null)
    {
        var kinds = new HashSet<WorkKind>();
        bool scheduledCapture = false;
        bool scheduledStages = false;
        foreach (var schedule in schedules)
        {
            if (!PipelineConstants.SchedulableKinds.Contains(schedule.Kind))
                return RegistrationErrors.Invalid($"A schedule row cannot run '{schedule.Kind}'; declare a sweep as Post Preview Capture, refresh and check rows.");
            if (!kinds.Add(schedule.Kind))
                return RegistrationErrors.Invalid($"A pipeline holds one schedule row per kind; '{schedule.Kind}' repeats.");
            if (ValidateScheduleSpec(schedule) is { } specError)
                return specError;

            if (schedule.Stage is { } stage)
            {
                if (stage.CatalogUrl is not null)
                    return RegistrationErrors.Invalid("Discovery entry points come from the source catalog.");
                if (schedule.Kind == WorkKind.PostFollowUpCapture && stage.BatchSize is < 1 or > PipelineConstants.MaxPostFollowUpCaptureBatch)
                    return RegistrationErrors.Invalid($"The Post FollowUp Capture batch size must be 1–{PipelineConstants.MaxPostFollowUpCaptureBatch}.");
                if (schedule.Kind == WorkKind.PostContentProcessing && stage.BatchSize is < 1 or > PipelineConstants.MaxItemsCap)
                    return RegistrationErrors.Invalid($"The Post Content Processing batch size must be 1–{PipelineConstants.MaxItemsCap}.");
                if (schedule.Kind is not (WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture or WorkKind.PostContentProcessing)
                    || ((stage.TitleContains is not null || stage.PublishedSinceUtc is not null || stage.Model is not null || stage.Processor is not null
                        || stage.PromptVersion is not null)
                        && schedule.Kind != WorkKind.PostContentProcessing)
                    || (stage.Walk is not null && schedule.Kind != WorkKind.PostPreviewCapture)
                    || (stage.Parallel is not null && schedule.Kind != WorkKind.PostFollowUpCapture)
                    || (stage.GapMs is not null && schedule.Kind is not (WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture)))
                    return RegistrationErrors.Invalid("These stage settings do not apply to this work kind.");
                if (stage.GapMs is < 0 or > PipelineConstants.MaxGapMs)
                    return RegistrationErrors.Invalid($"The request gap must be 0–{PipelineConstants.MaxGapMs} ms.");
                if (stage.Parallel is < 1 or > PipelineConstants.MaxParallel)
                    return RegistrationErrors.Invalid($"Parallel fetches must be 1–{PipelineConstants.MaxParallel}.");
                if (stage.TitleContains is { Length: > 200 } || stage.Model is { Length: > 100 } || stage.Processor is { Length: > 100 })
                    return RegistrationErrors.Invalid("A stage setting is too long.");
                if (stage.PromptVersion is <= 0)
                    return RegistrationErrors.Invalid("The prompt version must be a positive integer.");
                if (stage.Processor is { } processor && processor != ICaptureProcessor.DefaultKey
                    && hasProcessor?.Invoke(processor) != true)
                    return RegistrationErrors.Invalid("Select a registered capture processor.");
                if ((stage.Processor ?? ICaptureProcessor.DefaultKey) == ICaptureProcessor.DefaultKey
                    && (!string.IsNullOrWhiteSpace(stage.Model) || stage.PromptVersion is not null))
                    return RegistrationErrors.Invalid("The saved-reading processor does not use a model; select a model processor.");
            }

            if (!TimeZoneInfo.TryFindSystemTimeZoneById(schedule.TimeZone, out _))
                return RegistrationErrors.Invalid($"'{schedule.TimeZone}' is not a known time zone.");
            if (schedule.Window is { } window && window.Start == window.End)
                return RegistrationErrors.Invalid("A schedule window must not open and close at the same time.");
            if (ValidateFirstSlot(schedule, now ?? TimeProvider.System.GetUtcNow()) is { } slotError)
                return slotError;

            if (schedule.Enabled && schedule.Mode != ScheduleMode.Manual)
            {
                scheduledCapture |= schedule.Kind == WorkKind.Capture;
                scheduledStages |= schedule.Kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture
                    && !(schedule.Stage?.Disabled ?? disabledStages?.Contains(schedule.Kind) ?? false);
            }
        }

        return scheduledCapture && scheduledStages ? RegistrationErrors.Invalid(SchedulePathConflict) : null;
    }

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

    /// <summary>Merges an update's limits into the stored ones: each stated value replaces the stored one, and a
    /// stated maximum of pages must be 1–<see cref="PipelineConstants.MaxPagesOnUpdate"/>.</summary>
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

    /// <summary>Normalizes a stated post publisher key: trimmed, lowercased, snake_case within
    /// <see cref="PostSourceConstants.MaxPostPublisherKeyLength"/>; null when the request states none.</summary>
    public static (string? Key, AppError? Error) NormalizePostPublisherKey(string? key)
    {
        var value = key?.Trim().ToLowerInvariant();

        if (string.IsNullOrEmpty(value))
            return (null, null);

        return value.Length <= PostSourceConstants.MaxPostPublisherKeyLength && PostPublisherKeyPattern().IsMatch(value)
            ? (value, null)
            : (null, RegistrationErrors.Invalid(
                $"The key must be 1–{PostSourceConstants.MaxPostPublisherKeyLength} lowercase letters, digits and single inner underscores."));
    }

    /// <summary>Derives a post publisher's key from its name: accents and apostrophes dropped, every other run outside
    /// a–z and 0–9 one underscore, cut to <see cref="PostSourceConstants.MaxPostPublisherKeyLength"/>; <c>publisher</c> when
    /// nothing is left.</summary>
    public static string DerivePostPublisherKey(string name)
    {
        var folded = ApostrophePattern().Replace(name.Normalize(NormalizationForm.FormKD).ToLowerInvariant(), string.Empty);
        var slug = NonSlugPattern().Replace(folded, "_").Trim('_');

        if (slug.Length > PostSourceConstants.MaxPostPublisherKeyLength)
            slug = slug[..PostSourceConstants.MaxPostPublisherKeyLength].TrimEnd('_');

        return slug.Length == 0 ? "publisher" : slug;
    }

    /// <summary>Declares the publisher of a source that names none: its site, named by the handle (cut to the name limit) and
    /// keyed by the handle's snake_case form. A handle with no a–z or 0–9 states no key, so it takes a free <c>publisher</c> one.</summary>
    public static PostPublisherDeclaration SitePublisher(string handle)
    {
        var key = DerivePostPublisherKey(handle);

        return new PostPublisherDeclaration
        {
            Name = handle.Length <= RegistrationConstants.MaxNameLength ? handle : handle[..RegistrationConstants.MaxNameLength],
            Key = key == "publisher" ? null : key,
        };
    }

    /// <summary>Numbers a derived key another publisher holds, <c>{key}_{ordinal}</c> within
    /// <see cref="PostSourceConstants.MaxPostPublisherKeyLength"/>; the first ordinal is the key itself.</summary>
    public static string NumberPostPublisherKey(string key, int ordinal)
    {
        if (ordinal < 2)
            return key;

        var suffix = "_" + ordinal.ToString(CultureInfo.InvariantCulture);
        var room = PostSourceConstants.MaxPostPublisherKeyLength - suffix.Length;

        return (key.Length <= room ? key : key[..room].TrimEnd('_')) + suffix;
    }

    /// <summary>Normalizes a post publisher's description: trimmed, null when blank, within
    /// <see cref="PostSourceConstants.MaxPostPublisherDescriptionLength"/>.</summary>
    public static (string? Description, AppError? Error) NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return (null, null);

        return trimmed.Length <= PostSourceConstants.MaxPostPublisherDescriptionLength
            ? (trimmed, null)
            : (null, RegistrationErrors.Invalid($"The description must be at most {PostSourceConstants.MaxPostPublisherDescriptionLength} characters."));
    }

    /// <summary>Builds the canonical scope key: <c>*</c> for the whole source, else the normalized URL and the parameters
    /// sorted by name, query-encoded.</summary>
    public static (string? ScopeKey, AppError? Error) CanonicalScopeKey(PipelineScope? scope)
    {
        var url = scope?.Url?.Trim();
        var parameters = scope?.Parameters ?? new Dictionary<string, string>();

        if (scope?.RestrictToPath == true && string.IsNullOrEmpty(url))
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

        var key = (scope?.RestrictToPath == true ? "path:" : string.Empty) + string.Join('&', parts);
        return key.Length <= PipelineConstants.MaxScopeKeyLength
            ? (key, null)
            : (null, RegistrationErrors.Invalid($"A pipeline's scope must stay within {PipelineConstants.MaxScopeKeyLength} characters."));
    }

    /// <summary>Normalizes a scope URL: lowercase scheme and host, no default port or fragment, query sorted by name.</summary>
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

    private static AppError? ValidateScheduleSpec(ScheduleDeclaration schedule) => schedule.Mode switch
    {
        ScheduleMode.Interval when schedule.Every is not { } every || every < PipelineConstants.MinIntervalFor(schedule.Kind) =>
            RegistrationErrors.Invalid(schedule.Kind == WorkKind.PostFollowUpCapture
                ? $"A Post FollowUp Capture interval schedule runs every {PipelineConstants.MinPostFollowUpCaptureInterval.TotalSeconds:0} seconds or more."
                : $"An interval schedule runs every {PipelineConstants.MinInterval.TotalMinutes:0} minutes or more."),
        ScheduleMode.Interval when schedule.Cron is not null => RegistrationErrors.Invalid("An interval schedule takes no cron expression."),
        ScheduleMode.Cron when !IsCron(schedule.Cron) =>
            RegistrationErrors.Invalid("A cron schedule needs a five- or six-field cron expression."),
        ScheduleMode.Cron when !CronExpression.TryParse(schedule.Cron!, CronFormatOf(schedule.Cron!), out _) =>
            RegistrationErrors.Invalid($"The {ScheduleKindName(schedule.Kind)} schedule's cron expression '{schedule.Cron}' cannot be read."),
        ScheduleMode.Cron when schedule.Every is not null => RegistrationErrors.Invalid("A cron schedule takes no interval."),
        ScheduleMode.Adaptive when schedule.Every is not { } min || min < PipelineConstants.MinIntervalFor(schedule.Kind)
                                   || schedule.MaxEvery is not { } max || max < min =>
            RegistrationErrors.Invalid(schedule.Kind == WorkKind.PostFollowUpCapture
                ? "An adaptive schedule needs a shortest interval of at least fifteen seconds and a longest at or above it."
                : "An adaptive schedule needs a shortest interval of at least five minutes and a longest at or above it."),
        _ => null,
    };

    /// <summary>Validates one step's lane and monthly cap.</summary>
    private static AppError? ValidateStep(string stepKey, string? lane, decimal? maxUsdPerMonth)
    {
        if (lane is not null && !IsKey(lane))
            return RegistrationErrors.Invalid($"The lane of step '{stepKey}' must match {StepConstants.KeyPattern}.");

        return maxUsdPerMonth is < 0 ? RegistrationErrors.Invalid($"The step '{stepKey}' has a negative monthly cap.") : null;
    }

    private static bool IsKey(string value) => KeyPattern().IsMatch(value);

    private static bool IsCron(string? cron) =>
        cron is not null && cron.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length is 5 or 6;

    /// <summary>Reads a cron expression's format as the scheduler does: six fields carry seconds.</summary>
    private static CronFormat CronFormatOf(string cron) =>
        cron.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length == 6 ? CronFormat.IncludeSeconds : CronFormat.Standard;

    /// <summary>Refuses a row that is not manual when the scheduler could compute no first slot for it, such as a cron that
    /// never names a time inside its daily window, or a date that never occurs.</summary>
    private static AppError? ValidateFirstSlot(ScheduleDeclaration schedule, DateTimeOffset now)
    {
        if (schedule.Mode == ScheduleMode.Manual)
            return null;

        // A disabled row is checked as if enabled, so enabling it later cannot leave it with no slot.
        var model = new ScheduleModel
        {
            Id = Guid.Empty, Kind = schedule.Kind, Mode = schedule.Mode, Every = schedule.Every, MaxEvery = schedule.MaxEvery,
            Cron = schedule.Cron, TimeZone = schedule.TimeZone, Window = schedule.Window, Enabled = true, Stage = schedule.Stage,
        };

        return ScheduleCalculator.Next(model, now, first: true) is null
            ? RegistrationErrors.Invalid(schedule.Window is null
                ? $"The {ScheduleKindName(schedule.Kind)} schedule never falls due: its cron expression '{schedule.Cron}' names no time that occurs."
                : $"The {ScheduleKindName(schedule.Kind)} schedule never falls due: its cron expression '{schedule.Cron}' names no time inside its daily window.")
            : null;
    }

    /// <summary>Names a schedule kind in messages and log text: a stage by its full name, any other kind in lower case.</summary>
    internal static string ScheduleKindName(WorkKind kind) => kind switch
    {
        WorkKind.PostPreviewCapture => "Post Preview Capture",
        WorkKind.PostFollowUpCapture => "Post FollowUp Capture",
        WorkKind.PostContentProcessing => "Post Content Processing",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private static string? NormalizeHost(string value)
    {
        var host = value.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(value, UriKind.Absolute, out var uri)
            ? uri.Host
            : value.Split('/', 2)[0].Split(':', 2)[0];
        host = host.Trim().TrimEnd('.');

        if (host.Length == 0)
            return null;

        try
        {
            host = Idn.GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        return Uri.CheckHostName(host) == UriHostNameType.Dns ? host : null;
    }

    private static string? NormalizeTelegram(string value)
    {
        var name = value.ToLowerInvariant();
        foreach (var prefix in new[] { "https://t.me/s/", "https://t.me/", "http://t.me/", "t.me/s/", "t.me/", PostSourceConstants.TelegramHandlePrefix, "@" })
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                name = name[prefix.Length..];
                break;
            }
        }

        name = name.Split('/', 2)[0];
        return TelegramPattern().IsMatch(name) ? PostSourceConstants.TelegramHandlePrefix + name : null;
    }

    private static string? NormalizePlain(string value)
    {
        var handle = value.TrimStart('@').ToLowerInvariant();
        return handle.Length > 0 && !handle.Any(char.IsWhiteSpace) ? handle : null;
    }

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex SlugPattern();

    /// <summary>Matches a post publisher key, the pattern <c>ck_post_publishers_key</c> holds.</summary>
    [GeneratedRegex("^[a-z0-9]+(?:_[a-z0-9]+)*$")]
    private static partial Regex PostPublisherKeyPattern();

    /// <summary>Matches the combining accents a decomposed name carries, and the apostrophes a slug drops.</summary>
    [GeneratedRegex("[\\u0300-\\u036f\\u02bb\\u02bc\\u2018\\u2019'`]")]
    private static partial Regex ApostrophePattern();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugPattern();

    [GeneratedRegex(StepConstants.KeyPattern)]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^[a-z][a-z0-9_]{3,31}$")]
    private static partial Regex TelegramPattern();
}
