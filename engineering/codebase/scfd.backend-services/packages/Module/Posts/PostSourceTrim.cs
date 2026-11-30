using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Narrows a post to what a reader of some of its sources may see: the one rule a tenant's post read and a
/// tenant's selector event both apply.</summary>
internal static class PostSourceTrim
{
    /// <summary>Keeps only a post's links from <paramref name="sources"/> and the field sources that name a kept link.</summary>
    /// <param name="post">The post as stored.</param>
    /// <param name="sources">The sources whose links the reader may see.</param>
    /// <returns>The post itself when every link is kept, else a copy without the other links.</returns>
    internal static PostModel Trim(PostModel post, IReadOnlySet<Guid> sources)
    {
        if (post.Links.All(link => sources.Contains(link.SourceId)))
            return post;

        var kept = post.Links.Where(link => sources.Contains(link.SourceId)).ToArray();
        var keptIds = kept.Select(link => link.Id).ToHashSet();

        return post with
        {
            Links = kept,
            FieldSources = post.FieldSources.Where(pair => keptIds.Contains(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value),
        };
    }
}
