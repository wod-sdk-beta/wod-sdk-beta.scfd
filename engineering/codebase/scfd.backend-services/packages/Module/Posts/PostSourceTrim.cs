using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Narrows a post to what a reader of some of its sources may see: the one rule a tenant's post read, a tenant's
/// source posts read, a tenant's delivery events and a tenant's selector verdict all apply.</summary>
internal static class PostSourceTrim
{
    /// <summary>Keeps only a post's links from <paramref name="sources"/>, the field sources that name a kept link, and a kept
    /// link's duplicate reference only when its reference link is of <paramref name="sources"/> too.</summary>
    /// <param name="post">The post as stored.</param>
    /// <param name="sources">The sources whose links the reader may see.</param>
    /// <returns>The post itself when every link, every duplicate reference and every field source is kept, else a copy
    /// without the others.</returns>
    internal static PostModel Trim(PostModel post, IReadOnlySet<Guid> sources)
    {
        if (post.Links.All(link => sources.Contains(link.SourceId) && Shown(link.Duplicate, sources))
            && post.FieldSources.Values.All(id => post.Links.Any(link => link.Id == id)))
            return post;

        var kept = post.Links.Where(link => sources.Contains(link.SourceId))
            .Select(link => Shown(link.Duplicate, sources) ? link : link with { Duplicate = null }).ToArray();
        var keptIds = kept.Select(link => link.Id).ToHashSet();

        return post with
        {
            Links = kept,
            FieldSources = post.FieldSources.Where(pair => keptIds.Contains(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value),
        };
    }

    /// <summary>Returns the copy of a post a tenant may receive: without its links from <paramref name="hidden"/>, a pool's
    /// sources that are not pool-shareable, and with only the field sources that name a kept link. A pool post without links,
    /// a merge's loser, is only its <see cref="Stub"/>: nothing tells which source its content came from.</summary>
    /// <param name="post">The post as stored.</param>
    /// <param name="hidden">The pool's sources a tenant may not see, empty when every one is pool-shareable; null for a
    /// tenant's own container, whose posts are never narrowed.</param>
    /// <returns>The post itself in a tenant's own container or when nothing is hidden, the stub of a pool post without links, a
    /// trimmed copy otherwise (<see cref="ForReader"/>), and null when the post has links and every one is hidden, so the
    /// tenant receives nothing of it.</returns>
    internal static PostModel? ForTenant(PostModel post, IReadOnlySet<Guid>? hidden) =>
        hidden is null ? post
        : post.Links.Count == 0 ? Stub(post)
        : hidden.Count == 0 ? post
        : ForReader(post, post.Links.Select(link => link.SourceId).Concat(post.Links.Select(link => link.Duplicate?.ReferenceSourceId).OfType<Guid>())
            .Where(source => !hidden.Contains(source)).ToHashSet());

    /// <summary>Returns the copy of a pool post a reader of some of the pool's sources may receive (<see cref="Trim(PostModel, IReadOnlySet{Guid})"/>),
    /// or null when none of its links is of <paramref name="sources"/>. A post without links, a merge's loser whose links
    /// moved to the survivor, is withheld too: nothing tells which source its content came from.</summary>
    /// <param name="post">The post as stored.</param>
    /// <param name="sources">The sources whose links the reader may see.</param>
    /// <returns>The trimmed post, or null when it has no link left.</returns>
    internal static PostModel? ForReader(PostModel post, IReadOnlySet<Guid> sources)
    {
        var copy = Trim(post, sources);

        return copy.Links.Count == 0 ? null : copy;
    }

    /// <summary>Returns what a tenant's delivery event carries of a pool post without links: its identity, container, state,
    /// revision, times and merge pointer (<see cref="PostModel.MergedInto"/>), with an empty base that keeps only its schema
    /// and extraction versions, and no field source or link. A consumer still learns that its copy was merged or removed.</summary>
    /// <param name="post">The post as stored.</param>
    /// <returns>The stub copy.</returns>
    internal static PostModel Stub(PostModel post) => post with
    {
        Base = new PostEnvelope
        {
            Extraction = new ExtractionStamp { NormVersion = post.Base.Extraction.NormVersion, RulesVersion = post.Base.Extraction.RulesVersion },
        },
        FieldSources = new Dictionary<string, Guid>(),
        Links = [],
    };

    /// <summary>Narrows a source post to what a reader of some of its container's sources may see: its duplicate reference
    /// only when the reference link is of <paramref name="sources"/>. A tenant's read of a pool source's posts applies it.</summary>
    /// <param name="post">The source post as read.</param>
    /// <param name="sources">The sources whose links the reader may see.</param>
    /// <returns>The post itself when its duplicate reference may stay, else a copy without it.</returns>
    internal static SourcePostModel Trim(SourcePostModel post, IReadOnlySet<Guid> sources) =>
        Shown(post.Duplicate, sources) ? post : post with { Duplicate = null };

    /// <summary>Tells whether a duplicate reference may stay: none, or one whose reference link's source is readable.</summary>
    private static bool Shown(PostDuplicateModel? duplicate, IReadOnlySet<Guid> sources) =>
        duplicate is null || (duplicate.ReferenceSourceId is { } source && sources.Contains(source));
}
