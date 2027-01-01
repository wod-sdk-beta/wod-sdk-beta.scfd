using System.Linq.Expressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Extensions;

/// <summary>Validates the lists of a pushed capture and envelope.</summary>
internal static class PostListValidationExtensions
{
    /// <summary>Limits a list, then validates each item of one that fits; a null list passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <typeparam name="TItem">The item type.</typeparam>
    /// <param name="validator">The validator of the type that holds the list.</param>
    /// <param name="list">The member that holds the list.</param>
    /// <param name="rules">The rules of one item.</param>
    internal static void RuleForObjects<T, TItem>(
        this AbstractValidator<T> validator,
        Expression<Func<T, IEnumerable<TItem>>> list,
        Action<InlineValidator<TItem>> rules) where TItem : class
    {
        validator
            .RuleFor(list)
            .MustHaveAtMost(PostCaptureConstants.MaxItems)
            .DependentRules(() => validator.RuleForEach(list)
                .Cascade(CascadeMode.Continue)
                .NotNull()
                .ChildRules(rules));
    }

    /// <summary>Limits a list of texts and the length of each; a null list passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="validator">The validator of the type that holds the list.</param>
    /// <param name="list">The member that holds the list.</param>
    internal static void RuleForTexts<T>(this AbstractValidator<T> validator, Expression<Func<T, IEnumerable<string>>> list)
    {
        validator
            .RuleFor(list)
            .MustHaveAtMost(PostCaptureConstants.MaxItems)
            .DependentRules(() => validator.RuleForEach(list)
                .Cascade(CascadeMode.Continue)
                .NotNull()
                .MaximumLength(PostCaptureConstants.MaxTextLength));
    }
}
