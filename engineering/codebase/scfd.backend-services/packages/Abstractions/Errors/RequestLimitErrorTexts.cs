using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Errors;

/// <summary>Holds the text of the page size every bounded read takes.</summary>
public static class RequestLimitErrorTexts
{
    /// <summary>Holds the text for a limit outside its bounds.</summary>
    public static readonly ErrorText OutOfRange = new("request.limit_out_of_range",
        "The limit must be between {From} and {To}.");
}
