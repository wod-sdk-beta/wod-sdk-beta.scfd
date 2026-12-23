using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Holds which pipelines found each link of a <see cref="FakePostBroker"/>, as the module's table does.</summary>
/// <remarks>Used under the post store's lock; of a link saved before it, only the first finder is known.</remarks>
internal sealed class FakeLinkFinders
{
    private readonly FakePostBroker posts;
    private readonly Dictionary<Guid, HashSet<Guid>> finders;

    internal FakeLinkFinders(FakePostBroker posts)
    {
        this.posts = posts;

        lock (posts.Gate) finders = posts.Links().ToDictionary(link => link.Id, link => link.FoundFirstBy is { } first ? new HashSet<Guid> { first } : []);
    }

    /// <summary>Records who found a captured link and returns those that are new to it, by id.</summary>
    /// <param name="linkId">The captured link.</param>
    /// <param name="runId">The run that captured it, or null for an import.</param>
    /// <param name="foundBy">The new finders the post store names.</param>
    /// <remarks>A run of any type finds the link its capture brought; the post store leaves out a check or refresh.</remarks>
    internal IReadOnlyCollection<Guid> Record(Guid linkId, Guid? runId, IReadOnlyCollection<Guid> foundBy)
    {
        bool isNewLink = !finders.TryGetValue(linkId, out var known);
        if (known is null) finders[linkId] = known = [];
        var found = isNewLink && foundBy.Count == 0 && posts.PipelineFor(runId) is { } pipelineId ? [pipelineId] : foundBy;

        return [.. found.Order().Where(known.Add)];
    }

    /// <summary>Tells whether a pipeline found one of the post's links, or owns one that was only imported.</summary>
    internal bool IsFoundBy(PostModel post, PipelineModel pipeline) => LinkIds(post, pipeline).Any();

    /// <summary>Returns the links of a post that a pipeline found, or that an import gave its source.</summary>
    internal IEnumerable<Guid> LinkIds(PostModel post, PipelineModel pipeline)
    {
        var recorded = post.Links.Where(link => finders.TryGetValue(link.Id, out var known) && known.Contains(pipeline.Id)).Select(link => link.Id).ToList();

        // A pipeline declared after an import owns the imported links, though no capture named it.
        return recorded.Count > 0 || !posts.IsFoundBy(post.Id, pipeline) ? recorded
            : post.Links.Where(link => link.ContentSourceId == pipeline.ContentSourceId).Select(link => link.Id);
    }
}
