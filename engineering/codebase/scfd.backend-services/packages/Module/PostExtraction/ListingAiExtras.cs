using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Serialization;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Builds <c>extras.listingAi</c> for the <c>post.extracted</c> event of a done listing answer.</summary>
/// <remarks>Described in <c>engineering/development/extraction.md</c>.</remarks>
internal static class ListingAiExtras
{
    /// <summary>The key of the extras namespace on the delivered post's <c>base</c>.</summary>
    internal const string Key = "listingAi";

    /// <summary>The answer's schema, as the event names it.</summary>
    internal const string Schema = "extract-listing@2";

    /// <summary>Builds the extras value of a done answer.</summary>
    /// <param name="record">The stored answer, which must be done and carry its answer.</param>
    internal static JsonElement Build(PostExtractionRecord record)
    {
        return JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["schema"] = Schema,
            ["promptVersion"] = record.PromptVersion,
            ["model"] = record.Model,
            ["costMicroUsd"] = record.CostMicroUsd,
            ["revision"] = record.Revision,
            ["answer"] = record.Answer!.Answer,
            ["flags"] = record.Answer.Flags,
        }, JsonOptionsConstants.Default);
    }

    /// <summary>Names an answer's events within a post revision: <c>:ai{promptVersion}:{model}</c>.</summary>
    /// <remarks>An answer read at another revision adds <c>:r{revision}</c>, so it never stands for a newer one.</remarks>
    /// <param name="record">The stored answer.</param>
    /// <param name="postRevision">The revision the events are of.</param>
    internal static string ItemSuffix(PostExtractionRecord record, int postRevision)
    {
        return $":ai{record.PromptVersion}:{record.Model}" + (record.Revision == postRevision ? string.Empty : $":r{record.Revision}");
    }
}
