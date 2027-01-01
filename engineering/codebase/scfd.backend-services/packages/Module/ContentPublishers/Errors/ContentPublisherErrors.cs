using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;

/// <summary>Creates the errors of content publisher writes.</summary>
internal static class ContentPublisherErrors
{
    /// <summary>Creates the error for a name two publishers of one range propose, in any letter case.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="name">The proposed name.</param>
    /// <returns>The error.</returns>
    public static AppError NameRepeated(string key, string name)
    {
        return AppErrorFactory.Conflict($"Content publisher {key} and another one of the range both propose '{name}'.");
    }

    /// <summary>Creates the error for a logo upload Files answers with a file that holds other bytes.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="fileId">The answered file's id.</param>
    /// <returns>The error.</returns>
    public static AppError LogoMismatch(string key, Guid fileId)
    {
        return LogoConflict("LogoMismatch", $"Files answered the logo upload of content publisher {key} with file {fileId}, which holds other bytes.");
    }

    /// <summary>Creates the error for an uploaded logo Files does not serve.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="fileId">The answered file's id.</param>
    /// <returns>The error.</returns>
    public static AppError LogoUnserved(string key, Guid fileId)
    {
        return LogoConflict("LogoUnserved", $"Files does not serve file {fileId}, which it answered the logo upload of content publisher {key} with.");
    }

    /// <summary>Creates the error for a declared logo that is no SVG or that the allow-list refuses.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="failure">What is wrong with the logo.</param>
    /// <returns>The error.</returns>
    public static AppError LogoRefused(string key, string failure)
    {
        return ValidationError.From(
        [
            new FieldError { Property = "Logo", Code = "LogoRefused", Message = $"Content publisher {key}: {failure}" },
        ]);
    }

    /// <summary>Creates the error for a range with a name another writer took during the write.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeNameTaken()
    {
        return AppErrorFactory.Conflict("A publisher name of the range belongs to another publisher.");
    }

    // The code is what the sync's log event names; it carries no text.
    private static AppError LogoConflict(string code, string message)
    {
        return ValidationError.From([new FieldError { Property = "Logo", Code = code, Message = message }]) with
        {
            Type = AppErrorType.Conflict,
            Message = message,
        };
    }
}
