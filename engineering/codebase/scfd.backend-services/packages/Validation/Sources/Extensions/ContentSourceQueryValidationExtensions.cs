using System.Linq.Expressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Extensions;

/// <summary>Holds the rules the Posts and Processed queries of a source share.</summary>
internal static class ContentSourceQueryValidationExtensions
{
    /// <summary>Validates the search, filters, order and page of a query of a source's posts.</summary>
    /// <typeparam name="T">The query type.</typeparam>
    /// <param name="validator">The query's validator.</param>
    /// <param name="search">The text to find.</param>
    /// <param name="filters">The selected values by filter key.</param>
    /// <param name="sortType">The order.</param>
    /// <param name="limit">The page size.</param>
    /// <param name="cursor">The previous page's cursor.</param>
    internal static void RuleForSourceQuery<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string?>> search,
        Expression<Func<T, IEnumerable<KeyValuePair<string, IReadOnlyList<string>>>>> filters,
        Expression<Func<T, ContentSourcePostSortType?>> sortType,
        Expression<Func<T, int>> limit,
        Expression<Func<T, string?>> cursor)
    {
        validator.RuleFor(search)
            .MaximumLength(ContentSourcePostQuery.MaxSearchLength)
            .MustBeStorableText();

        validator.RuleFor(filters)
            .NotNull()
            .MustHaveAtMost(ContentSourcePostQuery.MaxFilters)
            .DependentRules(() => validator.RuleForEach(filters)
                .Cascade(CascadeMode.Continue)
                .OverrideIndexer((_, _, filter, _) => $"[{filter.Key}]")
                .ChildRules(filter =>
                {
                    filter.RuleFor(entry => entry.Key)
                        .MaximumLength(ContentSourcePostQuery.MaxFilterKeyLength)
                        .OverridePropertyName(string.Empty)
                        .WithName("Filter key");

                    filter.RuleFor(entry => entry.Value)
                        .MustHaveAtMost(ContentSourcePostQuery.MaxFilterValues)
                        .OverridePropertyName(string.Empty);

                    filter.RuleForEach(entry => entry.Value)
                        .MaximumLength(ContentSourcePostQuery.MaxFilterValueLength)
                        .OverridePropertyName(string.Empty)
                        .WithName("Filter value");
                }));

        validator.RuleFor(sortType)
            .IsInEnum();

        validator.RuleFor(limit)
            .InclusiveBetween(1, ContentSourcePostQuery.MaxLimit);

        validator.RuleFor(cursor)
            .MaximumLength(ContentSourcePostQuery.MaxCursorLength);
    }
}
