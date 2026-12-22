using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Counts the lookups of a Files store and answers its lookups and restores as a test scripts.</summary>
internal sealed class ScriptedFileStore(IFileStoreBroker inner) : IFileStoreBroker
{
    private int lookups;

    /// <summary>Gets how many file lookups the sync made.</summary>
    internal int Lookups => Volatile.Read(ref lookups);

    /// <summary>Gets or sets the answer a lookup gets instead of the store's own; null leaves the store to answer.</summary>
    internal Func<FileId, Result<FileModel>?>? Script { get; set; }

    /// <summary>Gets or sets the error every restore fails with; null leaves the store to answer.</summary>
    internal AppError? RestoreFailure { get; set; }

    /// <summary>Gets or sets what runs on every lookup and restore.</summary>
    internal Action? Called { get; set; }

    /// <inheritdoc />
    public Task<Result<FileModel>> GetAsync(FileId id, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref lookups);
        Called?.Invoke();

        return Script?.Invoke(id) is { } scripted ? Task.FromResult(scripted) : inner.GetAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<FileContent>> OpenReadAsync(FileId id, ByteRange? range = null, CancellationToken cancellationToken = default) =>
        inner.OpenReadAsync(id, range, cancellationToken);

    /// <inheritdoc />
    public Task<Result<FileContent>> OpenImageAsync(FileId id, string preset, CancellationToken cancellationToken = default) =>
        inner.OpenImageAsync(id, preset, cancellationToken);

    /// <inheritdoc />
    public Task<Result<FilePage>> ListAsync(FileQuery query, CancellationToken cancellationToken = default) =>
        inner.ListAsync(query, cancellationToken);

    /// <inheritdoc />
    public Task<Result<FileModel>> UpdateAsync(FileId id, FilePatch patch, CancellationToken cancellationToken = default) =>
        inner.UpdateAsync(id, patch, cancellationToken);

    /// <inheritdoc />
    public Task<Result<FileModel>> DeleteAsync(FileId id, CancellationToken cancellationToken = default) =>
        inner.DeleteAsync(id, cancellationToken);

    /// <inheritdoc />
    public Task<Result<FileModel>> RestoreAsync(FileId id, CancellationToken cancellationToken = default)
    {
        Called?.Invoke();

        return RestoreFailure is { } failure ? Task.FromResult(Result<FileModel>.Fail(failure)) : inner.RestoreAsync(id, cancellationToken);
    }
}
