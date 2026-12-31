using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Counts the uploads of a Files store and fails them when a test says so.</summary>
internal sealed class ScriptedFileUploads(IFileUploadsBroker inner) : IFileUploadsBroker
{
    private int _uploads;

    /// <summary>Gets how many uploads the sync attempted.</summary>
    internal int Uploads => Volatile.Read(ref _uploads);

    /// <summary>Gets or sets the error every upload fails with; null leaves the store to answer.</summary>
    internal AppError? Failure { get; set; }

    /// <summary>Gets or sets what runs on every upload.</summary>
    internal Action? Called { get; set; }

    /// <summary>Gets or sets whether an upload gets no answer and ends only with its token.</summary>
    internal bool IsSilent { get; set; }

    /// <inheritdoc />
    public async Task<Result<FileModel>> UploadAsync(
        Stream content,
        UploadSpec spec,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _uploads);
        Called?.Invoke();
        if (IsSilent)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        return Failure is { } failure ? Result<FileModel>.Fail(failure) : await inner.UploadAsync(content, spec, cancellationToken);
    }
}
