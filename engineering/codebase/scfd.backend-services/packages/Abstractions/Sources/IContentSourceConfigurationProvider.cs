namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>An optional adapter interface for safe, declarative console metadata.</summary>
public interface IContentSourceConfigurationProvider
{
    /// <summary>Describes local readiness and saved scope inputs, without I/O or disclosing secrets.</summary>
    /// <param name="source">The source already authorized for the caller.</param>
    ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source);

    /// <summary>Provides the source's time zone for dates without an offset, or uses the SCFD default.</summary>
    TimeZoneInfo? PostTimeZone(ContentSourceModel source)
    {
        return null;
    }

    /// <summary>Reads a declared source-specific facet from a stored post's address, without outbound I/O.</summary>
    /// <param name="key">The declared facet identifier.</param>
    /// <param name="url">The post's address at this source, when it has one.</param>
    /// <returns>The facet value, or null when the address names none.</returns>
    string? ReadPostFilter(string key, string? url)
    {
        return null;
    }
}
