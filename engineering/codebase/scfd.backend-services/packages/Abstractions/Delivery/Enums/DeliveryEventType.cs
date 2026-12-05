using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;

/// <summary>Refers to what an event of a subscription's log reports.</summary>
[JsonConverter(typeof(PascalCaseEnumConverter<DeliveryEventType>))]
public enum DeliveryEventType
{
    /// <summary>Refers to a post the subscription sees for the first time.</summary>
    [JsonStringEnumMemberName("post.new")]
    PostNew,

    /// <summary>Refers to a new revision of a post the subscription holds.</summary>
    [JsonStringEnumMemberName("post.changed")]
    PostChanged,

    /// <summary>Refers to an extraction that finished after its capture was delivered.</summary>
    [JsonStringEnumMemberName("post.extracted")]
    PostExtracted,

    /// <summary>Refers to a link moving between live, suspect, gone and relisted.</summary>
    [JsonStringEnumMemberName("link.state")]
    LinkState,

    /// <summary>Refers to a finished run, so a consumer tells "nothing new" from "unchecked".</summary>
    /// <remarks>Reserved: no step emits it yet.</remarks>
    [JsonStringEnumMemberName("pipeline.run")]
    PipelineRun,

    /// <summary>Refers to a pipeline's health change: blocked, restricted, unavailable, over budget.</summary>
    /// <remarks>Reserved: no step emits it yet.</remarks>
    [JsonStringEnumMemberName("pipeline.health")]
    PipelineHealth,

    /// <summary>Refers to a merge, carrying the loser and the survivor.</summary>
    [JsonStringEnumMemberName("post.merged")]
    PostMerged,

    /// <summary>Refers to an undone merge.</summary>
    [JsonStringEnumMemberName("post.unmerged")]
    PostUnmerged,

    /// <summary>Refers to a purged post, which a consumer must honour.</summary>
    /// <remarks>Reserved: no step emits it until the retention purge (events-integration #33)
    /// ships.</remarks>
    [JsonStringEnumMemberName("post.purged")]
    PostPurged,

    /// <summary>Refers to a post that came back after it was gone.</summary>
    /// <remarks>Reserved: a relist reaches subscribers as <see cref="LinkState"/> with state
    /// <c>relisted</c>.</remarks>
    [JsonStringEnumMemberName("post.relisted")]
    PostRelisted,

    /// <summary>Refers to a post the subscription holds whose newest revision no longer passes its filter or section.</summary>
    /// <remarks>It comes once; later revisions that still fail are withheld, lifecycle events still come, and the next revision
    /// that passes again arrives as <see cref="PostChanged"/>.</remarks>
    [JsonStringEnumMemberName("post.unmatched")]
    PostUnmatched,
}
