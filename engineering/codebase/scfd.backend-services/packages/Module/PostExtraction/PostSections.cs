using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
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
        return Key(services.GetService<SourceReaders>()?.Of(source) as IContentSourceSectionCatalog, source, address) ?? subject.Section;
    }

    /// <summary>Returns the key of the catalog section whose address is <paramref name="address"/>, or null.</summary>
    /// <param name="catalog">The adapter's catalog, or none.</param>
    /// <param name="source">The source the post came from.</param>
    /// <param name="address">The pipeline's scope address.</param>
    internal static string? Key(
        IContentSourceSectionCatalog? catalog,
        ContentSourceModel source,
        string address)
    {
        return catalog?.Sections(source).FirstOrDefault(section => ContentSourceQuerySections.IsSameSection(section.Url, address))?.Key;
    }
}
