using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

/// <summary>Validates the payload schema a subscription or a preview asks for.</summary>
/// <remarks>A misspelled schema would deliver the post form, so an unknown one is refused.</remarks>
internal static class SubscriptionSchemaValidationExtensions
{
    /// <summary>Requires a known schema; a null delivers the post form.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the schema.</param>
    internal static IRuleBuilderOptions<T, string?> MustBeSubscriptionSchema<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .Must((_, schema, context) =>
            {
                context.MessageFormatter.AppendArgument("PostSchema", PostEnvelopeConstants.Schema)
                    .AppendArgument("EventSchema", PostEnvelopeConstants.EventSchema);
                return schema is null or PostEnvelopeConstants.Schema or PostEnvelopeConstants.EventSchema;
            })
            .WithText(SubscriptionErrorTexts.SchemaUnknown);
    }
}
