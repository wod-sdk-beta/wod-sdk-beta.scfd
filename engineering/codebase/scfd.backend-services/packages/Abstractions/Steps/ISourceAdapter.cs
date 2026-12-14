using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Reads one kind of source by declaring steps.</summary>
/// <remarks>Register in code; a later adapter that serves the same source shadows an earlier one.</remarks>
public interface ISourceAdapter
{
    /// <summary>Gets the adapter's stable key, such as <c>jsonld-event</c> or <c>olx_uz_website</c>.</summary>
    string Key { get; }

    /// <summary>Tells whether the adapter serves a source.</summary>
    /// <param name="source">The registered source.</param>
    /// <returns><c>true</c> when the adapter can read the source.</returns>
    bool CanServe(ContentSourceModel source);

    /// <summary>Declares the adapter's steps and plans for a source.</summary>
    /// <param name="source">The registered source, with its capability policy.</param>
    /// <returns>The steps and plans, before the source's and the pipeline's layers.</returns>
    AdapterDescriptor Describe(ContentSourceModel source);
}
