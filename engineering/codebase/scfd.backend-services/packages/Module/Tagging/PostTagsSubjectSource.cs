using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Evals;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Resolves <c>scfd:post:{id}@{revision}</c> eval subjects to the use case's prompt variables.</summary>
/// <remarks>Described in <c>engineering/development/ai-operations.md</c> § Evals from stored posts.</remarks>
internal sealed class PostTagsSubjectSource(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IOptions<PostTagsOptions> options,
    IOptions<PostExtractionOptions> extraction,
    PostSections sections,
    ListingFieldMaps listingMaps) : IEvalSubjectSource
{
    /// <inheritdoc />
    public string Prefix => PostTagsConstants.SubjectPrefix;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string?>?> ResolveAsync(
        string useCase,
        string subject,
        CancellationToken cancellationToken = default)
    {
        bool tagging = useCase == PostTagsConstants.UseCase;

        if (!tagging && !PostExtractionConstants.UseCases.Contains(useCase) || !TryParse(subject, out var postId, out var revision))
            return null;

        var post = await PostgresPostTagsRepository.ReadSubjectAsync(dataSource, listingMaps, postId, cancellationToken);

        if (post is not { HasContentSourcesOn: true })
            return null;

        var envelope = revision is null || revision == post.Post.Revision ? post.Post.Base
            : await PostgresPostTagsRepository.ReadDeliveredBaseAsync(dataSource, postId, revision.Value, cancellationToken);

        if (envelope is null)
            return null;

        var category = envelope.SourceTags.Count > 0 ? string.Join(" › ", envelope.SourceTags.Take(5)) : post.Section;

        if (tagging)
        {
            var taxonomy = await PostgresPostTagsRepository.ReadTaxonomyAsync(dataSource, cancellationToken);

            return PostTagsContent.Variables(envelope, category, taxonomy.Rendered, options.Value.MaxTextChars, post.Post.FirstSeenAtUtc);
        }

        var tags = await PostgresPostExtractionRepository.ReadTagsAsync(dataSource, postId, PostTagsContent.Hash(envelope), cancellationToken);

        return tags is not null && PostExtractionConstants.UseCaseFor(tags.SubjectType) == useCase
            ? PostExtractionContent.VariablesFor(useCase, envelope, listingMaps, category, tags, extraction.Value.MaxTextChars, post.Post.FirstSeenAtUtc,
                useCase == PostExtractionConstants.ListingUseCase ? await sections.NameAsync(post, cancellationToken) : null)
            : null;
    }

    /// <summary>Parses <c>scfd:post:{id}</c> or <c>scfd:post:{id}@{revision}</c>.</summary>
    internal static bool TryParse(
        string? subject,
        out Guid postId,
        out int? revision)
    {
        postId = Guid.Empty;
        revision = null;

        if (subject is null || !subject.StartsWith(PostTagsConstants.SubjectPrefix, StringComparison.Ordinal))
            return false;

        var rest = subject.AsSpan(PostTagsConstants.SubjectPrefix.Length);
        int at = rest.IndexOf('@');
        if (at >= 0)
        {
            if (!int.TryParse(rest[(at + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
                return false;

            revision = parsed;
            rest = rest[..at];
        }

        return Guid.TryParseExact(rest, "D", out postId);
    }
}
