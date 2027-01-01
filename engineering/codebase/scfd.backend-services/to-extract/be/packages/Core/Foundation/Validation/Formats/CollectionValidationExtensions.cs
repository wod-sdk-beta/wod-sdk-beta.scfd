using FluentValidation;

namespace WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

/// <summary>Validates a list a request sends.</summary>
public static class CollectionValidationExtensions
{
    /// <summary>Holds the code of <see cref="MustHaveAtMost{T,TItem}"/>.</summary>
    public const string MaximumCountCode = "MaximumCountValidator";

    /// <summary>Limits how many items a list holds; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <typeparam name="TItem">The item type.</typeparam>
    /// <param name="rule">The rule over the list.</param>
    /// <param name="maxCount">The most items.</param>
    public static IRuleBuilderOptions<T, IEnumerable<TItem>?> MustHaveAtMost<T, TItem>(
        this IRuleBuilder<T, IEnumerable<TItem>?> rule,
        int maxCount)
    {
        return rule
            .Must((_, items, context) =>
            {
                context.MessageFormatter.AppendArgument("MaxCount", maxCount);
                return items is null || items.Take(maxCount + 1).Count() <= maxCount;
            })
            .WithErrorCode(MaximumCountCode)
            .WithMessage("Send {MaxCount} items or fewer.");
    }
}
