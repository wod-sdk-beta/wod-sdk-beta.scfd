using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Names the section a post came from, for the <c>{{section}}</c> prompt variable.</summary>
/// <remarks>Described in <c>engineering/development/extraction.md</c>.</remarks>
internal sealed class PostSections(IServiceProvider services)
{
    /// <summary>Names the section of <paramref name="subject"/>.</summary>
    /// <param name="subject">The post the pass reads.</param>
    /// <param name="ct">The token that cancels the read.</param>
    internal async Task<string?> NameAsync(PostTagsSubject subject, CancellationToken ct)
    {
        if (subject.SectionUrl is not { } address || subject.ContentSourceId is not { } contentSourceId
            || services.GetService<ScfdDbContext>() is not { } db)
            return subject.Section;

        var row = await db.ContentSourceSettings.AsNoTracking().FirstOrDefaultAsync(source => source.ContentSourceId == contentSourceId, ct);

        if (row is null)
            return subject.Section;

        var source = row.ToModel();
        var adapter = services.GetServices<ISourceAdapter>().LastOrDefault(candidate => candidate.CanServe(source));
        return Key(adapter as IContentSourceSectionCatalog, source, address) ?? subject.Section;
    }

    /// <summary>Returns the key of the catalog section whose address is <paramref name="address"/>, or null.</summary>
    /// <param name="catalog">The adapter's catalog, or none.</param>
    /// <param name="source">The source the post came from.</param>
    /// <param name="address">The pipeline's scope address.</param>
    internal static string? Key(IContentSourceSectionCatalog? catalog, ContentSourceModel source, string address) =>
        catalog?.Sections(source).FirstOrDefault(section => IsSameSection(section.Url, address))?.Key;

    /// <summary>Whether two addresses name one section.</summary>
    internal static bool IsSameSection(string expected, string? actual) =>
        Uri.TryCreate(expected, UriKind.Absolute, out var left) && Uri.TryCreate(actual, UriKind.Absolute, out var right)
        && Host(left) == Host(right) && left.PathAndQuery.TrimEnd('/') == right.PathAndQuery.TrimEnd('/');

    private static string Host(Uri uri) => uri.IdnHost.StartsWith("www.", StringComparison.Ordinal) ? uri.IdnHost[4..] : uri.IdnHost;
}
