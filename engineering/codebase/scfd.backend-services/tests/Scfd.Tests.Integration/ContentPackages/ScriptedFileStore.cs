using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Counts the lookups of a Files store and answers its lookups, reads and restores as a test scripts.</summary>
internal sealed class ScriptedFileStore(IFileStoreBroker inner) : IFileStoreBroker
{
    private int _lookups;

    /// <summary>Gets how many file lookups the sync made.</summary>
    internal int Lookups => Volatile.Read(ref _lookups);

    /// <summary>Gets or sets the answer a lookup gets instead of the store's own; null leaves the store to answer.</summary>
    internal Func<FileId, Result<FileModel>?>? Script { get; set; }

    /// <summary>Gets or sets the answer a read gets instead of the store's own; null leaves the store to answer.</summary>
    internal Func<FileId, Result<FileContent>?>? OpenScript { get; set; }

    /// <summary>Gets or sets the error every restore fails with; null leaves the store to answer.</summary>
    internal AppError? RestoreFailure { get; set; }

    /// <summary>Gets or sets what runs on every lookup, read and restore.</summary>
    internal Action? Called { get; set; }

    /// <summary>Gets or sets whether a call gets no answer and ends only with its token.</summary>
    internal bool IsSilent { get; set; }

    /// <summary>Gets or sets whether a lookup answers only once its token ended, as a broker that ignores it does.</summary>
    internal bool IsLate { get; set; }

    /// <inheritdoc />
    public async Task<Result<FileModel>> GetAsync(FileId id, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _lookups);
        Called?.Invoke();
        if (IsSilent)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        var answer = Script?.Invoke(id) ?? await inner.GetAsync(id, cancellationToken);
        if (IsLate)
            await Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith(static _ => { }, TaskScheduler.Default);

        return answer;
    }

    /// <inheritdoc />
    public async Task<Result<FileContent>> OpenReadAsync(
        FileId id,
        ByteRange? range = null,
        CancellationToken cancellationToken = default)
    {
        Called?.Invoke();
        if (IsSilent)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        return OpenScript?.Invoke(id) ?? await inner.OpenReadAsync(id, range, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<FileContent>> OpenImageAsync(
        FileId id,
        string preset,
        CancellationToken cancellationToken = default)
    {
        return inner.OpenImageAsync(id, preset, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<FilePage>> ListAsync(FileQuery query, CancellationToken cancellationToken = default)
    {
        return inner.ListAsync(query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<FileModel>> UpdateAsync(
        FileId id,
        FilePatch patch,
        CancellationToken cancellationToken = default)
    {
        return inner.UpdateAsync(id, patch, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<FileModel>> DeleteAsync(FileId id, CancellationToken cancellationToken = default)
    {
        return inner.DeleteAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<FileModel>> RestoreAsync(FileId id, CancellationToken cancellationToken = default)
    {
        Called?.Invoke();
        if (IsSilent)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        return RestoreFailure is { } failure ? Result<FileModel>.Fail(failure) : await inner.RestoreAsync(id, cancellationToken);
    }
}
