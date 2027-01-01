using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

/// <summary>Validates the start of a window of stored posts.</summary>
internal static class WindowValidationExtensions
{
    /// <summary>Requires a start that has come and reaches back no further than the limit; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the window's start.</param>
    /// <param name="clock">The clock the window is measured from.</param>
    /// <param name="inFuture">The text for a start that has not come.</param>
    /// <param name="tooOld">The text for a start too far back; it takes <c>{MaxDays}</c>.</param>
    internal static IRuleBuilderOptions<T, DateTimeOffset?> MustStartTheWindow<T>(
        this IRuleBuilder<T, DateTimeOffset?> rule,
        IUtcClock clock,
        ErrorText inFuture,
        ErrorText tooOld)
    {
        return rule
            .Must(since => since is null || since <= clock.UtcNow)
            .WithText(inFuture)
            .Must((_, since, context) =>
            {
                context.MessageFormatter.AppendArgument("MaxDays", SelectorRules.MaxWindowDays);
                return since is null || since >= clock.UtcNow.AddDays(-SelectorRules.MaxWindowDays);
            })
            .WithText(tooOld);
    }
}
