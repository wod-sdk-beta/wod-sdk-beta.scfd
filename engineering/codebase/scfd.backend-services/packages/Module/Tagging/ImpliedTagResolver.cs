using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents the tags a post's sections imply: the subject type and its nodes, primary first.</summary>
internal sealed record ImpliedTags(string SubjectType, IReadOnlyList<string> Nodes)
{
    /// <summary>Gets the row the post store keeps: no model, prompt version, English title or topics.</summary>
    internal StoredPostTags ToStored() => new(SubjectType, [.. Nodes.Select((node, index) => new PostTagsDomain(node, index == 0))], [], null,
        null, null, null, "evergreen", PostTagsConstants.SectionRule);
}

/// <summary>Reads the tags a post's sections imply (<see cref="SectionImpliedTags"/>).</summary>
/// <remarks>Described in <c>engineering/development/post-tags.md</c> § Which posts skip it.</remarks>
internal sealed class ImpliedTagResolver(IServiceProvider services)
{
    /// <summary>Resolves the tags the <paramref name="linkIds"/> sections imply; null when any implies none.</summary>
    /// <param name="connection">The connection the post write holds.</param>
    /// <param name="transaction">The write's transaction, or none.</param>
    /// <param name="linkIds">The links supplying the post's title and text.</param>
    /// <param name="ct">The token that cancels the read.</param>
    internal async Task<ImpliedTags?> ResolveAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, IReadOnlyList<Guid> linkIds, CancellationToken ct)
    {
        if (linkIds.Count == 0 || services.GetService<DbContextOptions<ScfdDbContext>>() is null)
            return null;

        var adapters = services.GetServices<ISourceAdapter>().Where(adapter => adapter is IContentSourceSectionCatalog).ToArray();

        if (adapters.Length == 0)
            return null;

        var addresses = new List<(Guid ContentSourceId, string? Address)>();
        await using (var command = connection.Command(transaction, """
                         SELECT l.content_source_id,pl.scope->>'url'
                         FROM scfd.post_links l
                         JOIN scfd.captures c ON c.id=l.latest_capture_id AND c.captured_at=l.latest_captured_at
                         JOIN scfd.runs r ON r.id=c.run_id
                         JOIN scfd.pipelines pl ON pl.id=r.pipeline_id
                         WHERE l.id=ANY(@links)
                         """, ("links", linkIds.ToArray())))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                addresses.Add((reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetString(1)));

        if (addresses.Count != linkIds.Count || addresses.Any(item => item.Address is null))
            return null;

        // Read over the write's own connection: under the posts lock it must never wait for a second one.
        await using var db = ActivatorUtilities.CreateInstance<ScfdDbContext>(services);
        db.Database.SetDbConnection(connection);
        var declared = new List<SectionImpliedTags>();
        foreach (var (contentSourceId, address) in addresses)
        {
            if (await db.ContentSourceSettings.AsNoTracking().FirstOrDefaultAsync(source => source.ContentSourceId == contentSourceId, ct) is not { } row)
                return null;

            var source = row.ToModel();

            if (adapters.LastOrDefault(adapter => adapter.CanServe(source)) is not IContentSourceSectionCatalog catalog
                || catalog.Sections(source).FirstOrDefault(section => ContentSourceQuerySections.IsSameSection(section.Url, address))?.ImpliedTags is not { } implied)
                return null;

            declared.Add(implied);
        }

        string subjectType = declared[0].SubjectType.Trim().ToLowerInvariant();

        if (PostExtractionConstants.UseCaseFor(subjectType) is null
            || declared.Any(implied => implied.SubjectType.Trim().ToLowerInvariant() != subjectType))
            return null;

        var nodes = declared.Select(implied => implied.Domain.Trim().ToLowerInvariant()).Distinct(StringComparer.Ordinal).ToArray();
        var known = new HashSet<string>(StringComparer.Ordinal);
        await using (var command = connection.Command(transaction,
                         "SELECT key FROM scfd.taxonomy_nodes WHERE is_active AND key=ANY(@nodes)", ("nodes", nodes)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                known.Add(reader.GetString(0));

        return nodes.All(known.Contains) ? new ImpliedTags(subjectType, nodes) : null;
    }
}
