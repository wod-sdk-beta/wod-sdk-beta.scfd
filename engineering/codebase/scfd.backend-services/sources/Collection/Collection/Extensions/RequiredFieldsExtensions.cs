using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Extensions;

/// <summary>Extends capture reading with the required-field check.</summary>
public static class RequiredFieldsExtensions
{
    /// <summary>Reads the document and fails a read whose capture misses a field its source always has.</summary>
    /// <param name="reader">The reader that parses the document and names the missing fields.</param>
    /// <param name="document">The fetched or rendered page.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The reader's result; a validation failure naming the fields when a capture misses one.</returns>
    public static async Task<Result<CaptureReadResult>> ReadWithRequiredFieldsAsync(this ICaptureReader reader,
        FetchedDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var read = await reader.ReadAsync(document, cancellationToken);
        if (read is not Result<CaptureReadResult>.Success success) return read;

        string[] missing = [.. success.Value.Captures.SelectMany(reader.MissingFields).Distinct(StringComparer.Ordinal)];

        return missing.Length == 0 ? read : Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(
            $"The parse missed {string.Join(" and ", missing)}, which this source always has."));
    }
}
