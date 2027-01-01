using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Observability.Logging;

/// <summary>Stands for an exception in a log sink, which renders whatever text the exception it gets returns.</summary>
/// <param name="source">The exception that was thrown.</param>
internal sealed class RedactedException(Exception source) : Exception(ExceptionNames.NameOf(source))
{
    private readonly string _text = ExceptionText.Of(source);

    /// <inheritdoc />
    public override string? StackTrace => source.StackTrace;

    /// <inheritdoc />
    public override string ToString()
    {
        return _text;
    }
}
