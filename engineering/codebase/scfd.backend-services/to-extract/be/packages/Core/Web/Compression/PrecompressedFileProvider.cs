using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace WoD.Sdk.Beta.Be.Web.Compression;

/// <summary>Reads the file a request asks for from its <c>.br</c> or <c>.gz</c> copy, when the caller takes it.</summary>
/// <remarks>Described in <c>precompressed-files.md</c>.</remarks>
/// <param name="files">The files as they are.</param>
internal sealed class PrecompressedFileProvider(IFileProvider files) : IFileProvider
{
    /// <summary>The codings a copy can carry; the first wins between two the caller wants equally.</summary>
    private static readonly (string Name, string Extension)[] Codings = [("br", ".br"), ("gzip", ".gz")];

    private readonly AsyncLocal<HttpContext?> _request = new();

    /// <summary>Holds the request while the rest of the pipeline looks its file up.</summary>
    /// <param name="context">The current request.</param>
    /// <param name="next">The rest of the pipeline.</param>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        _request.Value = context;
        await next(context);
    }

    /// <inheritdoc />
    public IFileInfo GetFileInfo(string subpath)
    {
        var file = files.GetFileInfo(subpath);
        // Only a GET or HEAD of this very file: anything else read here is read as it is.
        if (!file.Exists || _request.Value is not { } context || context.Request.Path.Value != subpath
            || !(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)))
            return file;

        // A copy older than its file holds the bytes of an earlier one.
        var copies = Codings
            .Select(coding => (coding.Name, File: files.GetFileInfo(subpath + coding.Extension)))
            .Where(candidate => candidate.File.Exists && candidate.File.LastModified >= file.LastModified)
            .ToList();
        if (copies.Count == 0)
            return file;

        var headers = context.Response.Headers;
        if (!headers.GetCommaSeparatedValues(HeaderNames.Vary).Contains(HeaderNames.AcceptEncoding, StringComparer.OrdinalIgnoreCase))
            headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);

        var accepted = context.Request.GetTypedHeaders().AcceptEncoding;
        var identity = QualityOf(accepted, "identity") ?? 0;
        var (name, copy) = copies
            .Select(candidate => (candidate.Name, candidate.File, Quality: QualityOf(accepted, candidate.Name) ?? QualityOf(accepted, "*") ?? 0))
            .Where(candidate => candidate.Quality > 0 && candidate.Quality >= identity)
            .OrderByDescending(candidate => candidate.Quality)
            .Select(candidate => (candidate.Name, candidate.File))
            .FirstOrDefault();
        if (copy is null)
            return file;

        // Set before the body is written, so response compression leaves it as it is.
        headers.ContentEncoding = name;
        return new EncodedFile(copy, file.Name);
    }

    /// <inheritdoc />
    public IDirectoryContents GetDirectoryContents(string subpath)
    {
        return files.GetDirectoryContents(subpath);
    }

    /// <inheritdoc />
    public IChangeToken Watch(string filter)
    {
        return files.Watch(filter);
    }

    /// <summary>Returns the quality the caller gives a coding it names, or null when it does not name it.</summary>
    private static double? QualityOf(IList<StringWithQualityHeaderValue> accepted, string coding)
    {
        return accepted.FirstOrDefault(
            entry => entry.Value.Equals(coding, StringComparison.OrdinalIgnoreCase)) is { } named
            ? named.Quality ?? 1
            : null;
    }

    /// <summary>A copy's bytes under its file's name; length and time, so the entity tag, are the copy's.</summary>
    private sealed class EncodedFile(IFileInfo copy, string name) : IFileInfo
    {
        /// <inheritdoc />
        public bool Exists => true;

        /// <inheritdoc />
        public long Length => copy.Length;

        /// <inheritdoc />
        public string? PhysicalPath => copy.PhysicalPath;

        /// <inheritdoc />
        public string Name => name;

        /// <inheritdoc />
        public DateTimeOffset LastModified => copy.LastModified;

        /// <inheritdoc />
        public bool IsDirectory => false;

        /// <inheritdoc />
        public Stream CreateReadStream()
        {
            return copy.CreateReadStream();
        }
    }
}
