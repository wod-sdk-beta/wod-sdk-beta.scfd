using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Errors;

/// <summary>Puts a refusal judged against stored data on a request's field.</summary>
internal static class AppErrorFieldExtensions
{
    /// <summary>Returns the keyed error as the error of one field, as the input rules answer.</summary>
    /// <param name="error">An error built from a declared text without arguments.</param>
    /// <param name="property">The member path, as a validator names it.</param>
    internal static ValidationError AtField(this AppError error, string property)
    {
        return ValidationError.From([new FieldError { Property = property, Code = error.MessageKey()!, Message = error.Message }])
            with { Message = error.Message };
    }

    /// <summary>Returns the keyed error as the error of each named field; its key and operands stay on the error.</summary>
    /// <param name="error">An error built from a declared text.</param>
    /// <param name="properties">The member paths that broke it, as a validator names them.</param>
    internal static ValidationError AtFields(this AppError error, params ReadOnlySpan<string> properties)
    {
        var operands = error.Metadata!.Where(entry => entry.Key != ErrorText.KeyMetadata).ToDictionary(entry => entry.Key, entry => entry.Value!);
        var fields = new FieldError[properties.Length];

        for (var index = 0; index < fields.Length; index++)
            fields[index] = new FieldError
            {
                Property = properties[index], Code = error.MessageKey()!, Message = error.Message, Params = operands.Count > 0 ? operands : null,
            };

        return ValidationError.From(fields) with { Message = error.Message, Metadata = error.Metadata };
    }
}
