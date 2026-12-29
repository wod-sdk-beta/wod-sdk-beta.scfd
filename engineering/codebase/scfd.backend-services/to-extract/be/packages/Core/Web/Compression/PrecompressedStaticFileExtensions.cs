using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace WoD.Sdk.Beta.Be.Web.Compression;

/// <summary>Serves static files from the compressed files made beside them at build time.</summary>
/// <remarks>Described in <c>precompressed-files.md</c>.</remarks>
public static class PrecompressedStaticFileExtensions
{
    /// <summary>Answers a web root file from its <c>.br</c> or <c>.gz</c> copy when the caller takes that coding.</summary>
    /// <param name="app">The application; call before anything that serves its web root.</param>
    public static WebApplication UsePrecompressedStaticFiles(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Without a web root, static files warn about it only while the provider stays the empty one.
        if (app.Environment.WebRootFileProvider is NullFileProvider)
            return app;

        var files = new PrecompressedFileProvider(app.Environment.WebRootFileProvider);
        app.Environment.WebRootFileProvider = files;
        app.Use(files.InvokeAsync);
        return app;
    }
}
