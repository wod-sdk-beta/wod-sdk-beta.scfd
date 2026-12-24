using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;

/// <summary>Creates the errors of content publisher writes.</summary>
internal static class ContentPublisherErrors
{
    /// <summary>Creates the error for a name two publishers of one range propose, in any letter case.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="name">The proposed name.</param>
    /// <returns>The error.</returns>
    public static AppError NameRepeated(string key, string name) =>
        AppErrorFactory.Conflict($"Content publisher {key} and another one of the range both propose '{name}'.");

    /// <summary>Creates the error for a logo upload Files answers with a file that holds other bytes.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="fileId">The answered file's id.</param>
    /// <returns>The error.</returns>
    public static AppError LogoMismatch(string key, Guid fileId) =>
        AppErrorFactory.Conflict($"Files answered the logo upload of content publisher {key} with file {fileId}, which holds other bytes.");

    /// <summary>Creates the error for a range with a name another writer took during the write.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeNameTaken() =>
        AppErrorFactory.Conflict("A publisher name of the range belongs to another publisher.");
}
