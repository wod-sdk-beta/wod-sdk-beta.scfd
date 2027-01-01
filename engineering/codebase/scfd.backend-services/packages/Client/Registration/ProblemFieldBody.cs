using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Registration;

/// <summary>Represents one refused field of the service's problem response.</summary>
/// <param name="Property">The field's path in the request body.</param>
/// <param name="Code">The stable code of the broken rule.</param>
/// <param name="Message">The rule's sentence.</param>
/// <param name="Params">The rule's operands.</param>
internal sealed record ProblemFieldBody(
    string? Property,
    string? Code,
    string? Message,
    JsonElement? Params)
{
    /// <summary>Returns the field error the service refused the request with.</summary>
    internal FieldError ToFieldError()
    {
        return new()
        {
            Property = Property ?? string.Empty, Code = Code ?? string.Empty, Message = Message ?? string.Empty,
            Params = ProblemParams.Read(Params) is { Count: > 0 } operands
                ? operands.Where(entry => entry.Value is not null).ToDictionary(entry => entry.Key, entry => entry.Value!, StringComparer.Ordinal) : null,
        };
    }
}
