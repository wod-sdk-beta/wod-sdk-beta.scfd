namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>An optional adapter interface for safe, declarative console metadata.</summary>
public interface IContentSourceConfigurationProvider
{
    /// <summary>Describes local readiness and saved scope inputs, without I/O or disclosing secrets.</summary>
    /// <param name="source">The source already authorized for the caller.</param>
    ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source);

    /// <summary>Provides the source's time zone for dates without an offset, or uses the SCFD default.</summary>
    TimeZoneInfo? PostTimeZone(ContentSourceModel source) => null;

    /// <summary>Reads a declared source-specific facet from the stored post, without outbound I/O.</summary>
    /// <param name="key">The declared facet identifier.</param>
    /// <param name="post">The stored summary for this source's post.</param>
    /// <param name="asOf">The reference instant used throughout the search.</param>
    /// <returns>The facet value, or null when the post has no applicable evidence.</returns>
    string? ReadPostFilter(string key, ContentSourcePostModel post, DateTimeOffset asOf) => null;
}
