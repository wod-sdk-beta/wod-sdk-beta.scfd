using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Scfd.Api.Configurations;

/// <summary>Unwraps a broker's result inside a host verb.</summary>
internal static class VerbResultExtensions
{
    /// <summary>Returns the success value, or refuses the command with the failure's message.</summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <param name="result">The broker's result.</param>
    /// <remarks>The verb catches its own exception only, so an <c>AppException</c> from deeper code still escapes.</remarks>
    internal static T ValueOrRefuse<T>(this Result<T> result) where T : notnull
    {
        return result.IsFailure(out var error, out var value) ? throw new VerbRefusal(error.Message) : value;
    }
}
