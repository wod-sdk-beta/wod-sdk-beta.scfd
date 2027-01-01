using System.Linq.Expressions;
using System.Text.Json;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates a selector as written: each rule judges a value in its stored form.</summary>
/// <remarks>So <see cref="SelectorRules.Normalize"/> changes no verdict, and a path points at what was sent.</remarks>
/// <seealso cref="SelectorDomainValidator"/>
/// <seealso cref="SelectorContentSourcesValidator"/>
internal sealed class SubscriptionSelectorValidator : AbstractValidator<SubscriptionSelector>
{
    private readonly SelectorDomainValidator _domainValidator = new();

    /// <summary>Creates the validator.</summary>
    public SubscriptionSelectorValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleForEach(selector => selector.SubjectTypes)
            .Cascade(CascadeMode.Continue)
            .Must((_, type, context) => IsNamed(context, "SubjectType", type))
            .WithText(SelectorErrorTexts.SubjectTypeUnknown);

        RuleFor(selector => selector.Domains)
            .Must((_, domains, context) => IsWithin(context, DistinctByKey(domains).Count(), SelectorRules.MaxDomains))
            .WithText(SelectorErrorTexts.TooManyDomains)
            .DependentRules(() => RuleFor(selector => selector.Domains)
                .Custom(ReportDomains));

        RuleForTerms(selector => selector.Topics, SelectorErrorTexts.TooManyTopics, SelectorRules.MaxTopics,
            "Topic", SelectorRules.IsTopic, SelectorErrorTexts.TopicMalformed);

        RuleForTerms(selector => selector.ExcludeDomains, SelectorErrorTexts.TooManyExcludedDomains, SelectorRules.MaxExcludeDomains,
            "DomainKey", SelectorRules.IsKey, SelectorErrorTexts.ExcludedDomainMalformed);

        RuleForTerms(selector => selector.ExcludeTopics, SelectorErrorTexts.TooManyExcludedTopics, SelectorRules.MaxTopics,
            "Topic", SelectorRules.IsTopic, SelectorErrorTexts.TopicMalformed);

        RuleFor(selector => selector.ExcludeTimeframes)
            .Must((_, timeframes, context) => IsWithin(context, (timeframes ?? []).Distinct().Count(), SelectorRules.MaxExcludeTimeframes))
            .WithText(SelectorErrorTexts.TooManyExcludedTimeframes)
            .DependentRules(() => RuleForEach(selector => selector.ExcludeTimeframes)
                .Cascade(CascadeMode.Continue)
                .Must((_, timeframe, context) => IsNamed(context, "Timeframe", timeframe))
                .WithText(SelectorErrorTexts.TimeframeUnknown));

        RuleFor(selector => selector.ContentSources)
            .SetValidator(new SelectorContentSourcesValidator());
    }

    private void RuleForTerms(
        Expression<Func<SubscriptionSelector, IEnumerable<string>>> terms,
        ErrorText tooMany,
        int maxCount,
        string argument,
        Func<string, bool> isWellFormed,
        ErrorText malformed)
    {
        RuleFor(terms)
            .Must((_, values, context) => IsWithin(context, SelectorRules.Clean(values).Count, maxCount))
            .WithText(tooMany)
            .DependentRules(() => RuleForEach(terms)
                .Cascade(CascadeMode.Continue)
                .Must((_, value, context) =>
                {
                    var term = SelectorRules.CleanOne(value);
                    context.MessageFormatter.AppendArgument(argument, term).AppendArgument("MaxLength", SelectorRules.MaxTopicLength);
                    return isWellFormed(term);
                })
                .WithText(malformed));
    }

    /// <summary>Judges each domain's first entry alone: the stored form drops a later entry of the same key.</summary>
    private void ReportDomains(IReadOnlyList<SelectorDomain> domains, ValidationContext<SubscriptionSelector> context)
    {
        foreach (var (index, domain) in DistinctByKey(domains))
            foreach (var failure in _domainValidator.Validate(domain).Errors)
            {
                failure.PropertyName = $"{context.PropertyPath}[{index}].{failure.PropertyName}";
                context.AddFailure(failure);
            }
    }

    private static IEnumerable<(int Index, SelectorDomain Domain)> DistinctByKey(IReadOnlyList<SelectorDomain>? domains)
    {
        return (domains ?? []).Index().Where(entry => entry.Item is not null)
            .DistinctBy(entry => SelectorRules.CleanOne(entry.Item.Key), StringComparer.Ordinal);
    }

    private static bool IsWithin<T>(
        ValidationContext<T> context,
        int count,
        int maxCount)
    {
        context.MessageFormatter.AppendArgument("MaxCount", maxCount);
        return count <= maxCount;
    }

    private static bool IsNamed<TEnum>(
        ValidationContext<SubscriptionSelector> context,
        string argument,
        TEnum value)
        where TEnum : struct, Enum
    {
        context.MessageFormatter.AppendArgument(argument, value.ToString()).AppendArgument("Allowed",
            string.Join(", ", Enum.GetValues<TEnum>().Select(member => JsonNamingPolicy.CamelCase.ConvertName(member.ToString()))));
        return Enum.IsDefined(value);
    }
}
