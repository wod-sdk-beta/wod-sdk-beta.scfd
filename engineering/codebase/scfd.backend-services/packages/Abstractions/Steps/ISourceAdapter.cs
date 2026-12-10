using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Reads one kind of source by declaring steps.</summary>
/// <remarks>A host registers each adapter in code; named brokers reference only this contract and core.</remarks>
public interface ISourceAdapter
{
    /// <summary>Gets the adapter's stable key, such as <c>jsonld-event</c> or <c>olx_uz_website</c>.</summary>
    string Key { get; }

    /// <summary>Tells whether the adapter serves a source; the most specific serving adapter wins.</summary>
    /// <param name="source">The registered source.</param>
    /// <returns><c>true</c> when the adapter can read the source.</returns>
    bool CanServe(PostSourceModel source);

    /// <summary>Declares the adapter's steps and plans for a source.</summary>
    /// <param name="source">The registered source, with its capability policy.</param>
    /// <returns>The steps and plans, before the source's and the pipeline's layers.</returns>
    AdapterDescriptor Describe(PostSourceModel source);
}
