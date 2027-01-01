using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Checks and orders the registered pipeline plans as one set, with no store access.</summary>
/// <remarks>The rules are listed in <c>packages/Abstractions/README.md</c>, under Pipeline plans.</remarks>
internal static partial class PipelinePlanRules
{
    private const int MaxTargetKeyLength = 64;

    /// <summary>Checks each plan against its source's package and each target against its plan.</summary>
    /// <param name="plans">The registered plans; one instance listed twice counts once.</param>
    /// <param name="packages">The loaded packages, which already passed their own composition rules.</param>
    /// <param name="now">The time a cadence's first run is computed from.</param>
    /// <returns>Every broken rule in registration order, or <see langword="null"/> when the set is valid.</returns>
    public static ValidationError? Validate(
        IReadOnlyList<PipelinePlanDeclaration> plans,
        IReadOnlyList<ContentPackageDeclaration> packages,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(packages);

        PipelinePlanDeclaration[] distinct = [.. Distinct(plans)];
        var sources = packages.SelectMany(package => package.ContentSources)
            .DistinctBy(source => source.Key).ToDictionary(source => source.Key);
        var categories = packages.SelectMany(package => package.CategoryBindings ?? [])
            .DistinctBy(binding => binding.ContentSourceKey)
            .ToDictionary(binding => binding.ContentSourceKey, binding => binding.ExternalCategoryType);

        FieldError[] errors =
        [
            .. Repeated(distinct, plan => plan.ContentSourceKey).Select(group =>
                Error("DuplicatePlan", nameof(PipelinePlanDeclaration.ContentSourceKey),
                    $"{group.Count()} pipeline plans name content source {group.Key}. Declare one plan for each source.")),
            .. distinct.SelectMany(plan => PlanErrors(plan, sources.GetValueOrDefault(plan.ContentSourceKey),
                categories.GetValueOrDefault(plan.ContentSourceKey), now)),
        ];

        return errors.Length == 0 ? null : ValidationError.From(errors);
    }

    /// <summary>Orders plans by source key, targets by key and operations by work kind.</summary>
    /// <param name="plans">The registered plans; one instance listed twice counts once.</param>
    /// <returns>The same declarations in one order, whatever order they were registered in.</returns>
    public static IReadOnlyList<PipelinePlanDeclaration> Normalize(IReadOnlyList<PipelinePlanDeclaration> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);

        return
        [
            .. Distinct(plans).OrderBy(plan => plan.ContentSourceKey.Value, StringComparer.Ordinal).Select(plan => plan with
            {
                Targets =
                [
                    .. plan.Targets.OrderBy(target => target.Key, StringComparer.Ordinal)
                        .Select(target => target with { Operations = [.. target.Operations.OrderBy(operation => operation.Type)] }),
                ],
            }),
        ];
    }

    private static IEnumerable<PipelinePlanDeclaration> Distinct(IReadOnlyList<PipelinePlanDeclaration> plans)
    {
        return plans.Distinct<PipelinePlanDeclaration>(ReferenceEqualityComparer.Instance);
    }

    private static IEnumerable<FieldError> PlanErrors(
        PipelinePlanDeclaration plan,
        ContentSourceSpec? source,
        Type? categoryType,
        DateTimeOffset now)
    {
        if (source is null)
            yield return Error("ForeignSource", nameof(PipelinePlanDeclaration.ContentSourceKey),
                $"A pipeline plan names content source {plan.ContentSourceKey}, which no loaded package declares.");

        foreach (var group in Repeated(plan.Targets, target => target.Key))
            yield return Error("DuplicateTargetKey", nameof(PipelineTargetSpec.Key),
                $"Target key {group.Key} is declared {group.Count()} times on {plan.ContentSourceKey}. Give each target its own key.");
        foreach (var group in Repeated(plan.Targets, target => target.Selection))
            yield return Error("DuplicateSelection", nameof(PipelineTargetSpec.Selection),
                $"Targets {Keys(group)} of {plan.ContentSourceKey} select the same part of the source. Declare one target for it.");
        foreach (var group in Repeated(plan.Targets, ScopeKey).Where(group => group.Key is not null))
            yield return Error("DuplicateUrl", nameof(PipelineTargetSpec.Url),
                $"Targets {Keys(group)} of {plan.ContentSourceKey} start from the same URL. Declare one target for it.");

        foreach (var target in plan.Targets)
            foreach (var (code, property, problem) in TargetProblems(target, source, categoryType, now))
                yield return Error(code, property, $"Target {target.Key} of {plan.ContentSourceKey}: {problem}");
    }

    private static IEnumerable<(string Code, string Property, string Problem)> TargetProblems(
        PipelineTargetSpec target,
        ContentSourceSpec? source,
        Type? categoryType,
        DateTimeOffset now)
    {
        if (target.Key.Length > MaxTargetKeyLength || !TargetKeyRegex().IsMatch(target.Key))
            yield return ("InvalidTargetKey", nameof(PipelineTargetSpec.Key),
                $"the key must be 1–{MaxTargetKeyLength} characters of lowercase snake_case.");
        if (target.Name?.Trim() is not { Length: > 0 and <= PipelineConstants.MaxNameLength } name || !StorableText.IsStorable(name))
            yield return ("InvalidName", nameof(PipelineTargetSpec.Name), $"the name must be 1–{PipelineConstants.MaxNameLength} characters.");

        var selection = target.Selection;
        if (new[] { selection.ExternalCategoryKey, selection.Region, selection.Section, selection.Locale }.All(string.IsNullOrWhiteSpace))
            yield return ("MissingSelection", nameof(PipelineTargetSpec.Selection), "the selection must state one or more members.");
        if (source is not null && selection.ExternalCategoryKey is { } category
            && (categoryType is null || !Enum.GetNames(categoryType).Select(SnakeCaseNames.Of).Contains(category)))
            yield return ("UnknownCategory", nameof(PipelineTargetSelection.ExternalCategoryKey), categoryType is null
                ? $"it selects category {category}, but the package binds no category enum to the source."
                : $"{category} is the snake_case name of no {categoryType.Name} member.");

        if (source is not null && !IsOnHost(target.Url, source.Url))
            yield return ("ForeignUrl", nameof(PipelineTargetSpec.Url), $"the URL must be an absolute https URL on {source.Url.IdnHost}.");
        else if (RegistrationRules.ValidateScope(ScopeOf(target)) is { } scopeError)
            yield return ("InvalidUrl", nameof(PipelineTargetSpec.Url), scopeError.Message);

        if (RegistrationRules.ValidateLimits(target.Limits) is { } limitError)
            yield return ("InvalidLimits", nameof(PipelineTargetSpec.Limits), limitError.Message);

        if (target.Operations.Count == 0)
            yield return ("MissingOperation", nameof(PipelineTargetSpec.Operations), "declare one or more operations.");

        var collecting = target.Operations.ToLookup(operation => PipelineAutoOff.IsCollecting(operation.Type));
        foreach (var operation in collecting[false])
            yield return ("ForeignOperation", nameof(PipelineOperationSpec.Type), $"{operation.Type} is no collecting work kind.");
        if (RegistrationRules.ValidateSchedules([.. collecting[true].Select(ToSchedule)], now) is { } scheduleError)
            yield return ("InvalidCadence", nameof(PipelineTargetSpec.Operations), scheduleError.Message);
    }

    /// <summary>Builds the schedule an operation asks for, as if an operator had turned it on.</summary>
    private static ScheduleDeclaration ToSchedule(PipelineOperationSpec operation)
    {
        return new()
        {
            Type = operation.Type, ModeType = operation.ModeType, Every = operation.Every, Cron = operation.Cron, TimeZone = operation.TimeZone,
        };
    }

    private static bool IsOnHost(string url, Uri sourceUrl)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
            && string.Equals(uri.IdnHost, sourceUrl.IdnHost, StringComparison.OrdinalIgnoreCase);
    }

    private static PipelineScope ScopeOf(PipelineTargetSpec target)
    {
        return new() { Url = target.Url };
    }

    private static string? ScopeKey(PipelineTargetSpec target)
    {
        return PipelineScopes.KeyOf(ScopeOf(target));
    }

    private static IEnumerable<IGrouping<TKey, TItem>> Repeated<TItem, TKey>(IEnumerable<TItem> items, Func<TItem, TKey> keyOf)
    {
        return items.GroupBy(keyOf).Where(group => group.Count() > 1);
    }

    private static string Keys(IEnumerable<PipelineTargetSpec> targets)
    {
        return string.Join(", ", targets.Select(target => target.Key));
    }

    private static FieldError Error(
        string code,
        string property,
        string message)
    {
        return new() { Property = property, Code = code, Message = message };
    }

    [GeneratedRegex(KeyConstants.SnakeCasePattern, RegexOptions.CultureInvariant)]
    private static partial Regex TargetKeyRegex();
}
