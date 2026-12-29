using System.Collections.Frozen;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Registration;

/// <summary>Reads the arguments of a refusal's sentence back from the service's problem response.</summary>
/// <remarks>Described in <c>packages/Abstractions/Errors/errors.md</c>.</remarks>
internal static class ProblemParams
{
    // A word among the arguments travels as its key; its declaration says it in any language.
    private static readonly FrozenDictionary<string, ErrorText> Words = typeof(ScfdErrorText).Assembly.DeclaredErrorTexts()
        .Where(text => text.Arguments.Count == 0).ToFrozenDictionary(text => text.Key, StringComparer.Ordinal);

    /// <summary>Returns the arguments by name, as the in-process form of the same error holds them.</summary>
    /// <param name="parameters">The body's <c>params</c>, or null.</param>
    internal static IReadOnlyDictionary<string, object?> Read(JsonElement? parameters) =>
        parameters is not { ValueKind: JsonValueKind.Object } values ? FrozenDictionary<string, object?>.Empty
            : values.EnumerateObject().DistinctBy(member => member.Name).ToDictionary(member => member.Name, member => Value(member.Value), StringComparer.Ordinal);

    private static object? Value(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
        JsonValueKind.Number when value.TryGetInt64(out long whole) => whole,
        JsonValueKind.Number when value.TryGetDecimal(out decimal number) => number,
        JsonValueKind.String when value.GetString() is { } text => Words.TryGetValue(text, out var word) ? word : text,
        _ => value.GetRawText(),
    };
}
