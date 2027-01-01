using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates one domain include of a selector and its exceptions, each in its stored form.</summary>
internal sealed class SelectorDomainValidator : AbstractValidator<SelectorDomain>
{
    /// <summary>Creates the validator.</summary>
    public SelectorDomainValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(domain => domain.Key)
            .Must((domain, _, context) =>
            {
                context.MessageFormatter.AppendArgument("DomainKey", SelectorRules.CleanOne(domain.Key));
                return HasKey(domain);
            })
            .WithText(SelectorErrorTexts.DomainKeyMalformed);

        When(HasKey, () => RuleFor(domain => domain.Except)
            .Must((domain, except, context) =>
            {
                context.MessageFormatter.AppendArgument("DomainKey", SelectorRules.CleanOne(domain.Key))
                    .AppendArgument("MaxCount", SelectorRules.MaxExcept);
                return SelectorRules.Clean(except).Count <= SelectorRules.MaxExcept;
            })
            .WithText(SelectorErrorTexts.TooManyExceptions)
            .DependentRules(() => RuleForEach(domain => domain.Except)
                .Cascade(CascadeMode.Continue)
                .Must((_, except, context) =>
                {
                    var key = SelectorRules.CleanOne(except);
                    context.MessageFormatter.AppendArgument("Except", key);
                    return SelectorRules.IsKey(key);
                })
                .WithText(SelectorErrorTexts.ExceptionMalformed)
                .Must((domain, except, context) =>
                {
                    var (key, parent) = (SelectorRules.CleanOne(except), SelectorRules.CleanOne(domain.Key));
                    context.MessageFormatter.AppendArgument("Except", key).AppendArgument("DomainKey", parent);
                    return !SelectorRules.IsKey(key) || key.StartsWith(parent + "/", StringComparison.Ordinal);
                })
                .WithText(SelectorErrorTexts.ExceptionOutsideDomain)));
    }

    private static bool HasKey(SelectorDomain domain)
    {
        return SelectorRules.IsKey(SelectorRules.CleanOne(domain.Key));
    }
}
