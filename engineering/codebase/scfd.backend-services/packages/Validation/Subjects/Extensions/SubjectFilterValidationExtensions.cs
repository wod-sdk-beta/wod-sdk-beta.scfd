using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects.Extensions;

/// <summary>Holds the filters the subject reads share.</summary>
internal static class SubjectFilterValidationExtensions
{
    /// <summary>Requires a subject type by name; a blank one passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the type as sent.</param>
    internal static IRuleBuilderOptions<T, string?> MustBeSubjectType<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .Must(value => SubjectQueryRules.TryRead<SubjectType>(value, out _))
            .WithText(SubjectErrorTexts.TypeUnknown);
    }

    /// <summary>Requires a taxonomy key; a blank one passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the domain as sent.</param>
    internal static IRuleBuilderOptions<T, string?> MustBeSubjectDomain<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .Must(value => SubjectQueryRules.Normalize(value) is not { } key || SubjectQueryRules.IsDomainKey(key))
            .WithText(SubjectErrorTexts.DomainMalformed);
    }

    /// <summary>Requires a year a filter takes; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the year.</param>
    internal static IRuleBuilderOptions<T, int?> MustBeSubjectYear<T>(this IRuleBuilder<T, int?> rule)
    {
        return rule
            .InclusiveBetween(SubjectQueryRules.MinYear, SubjectQueryRules.MaxYear)
            .WithText(SubjectErrorTexts.YearOutOfRange);
    }
}
