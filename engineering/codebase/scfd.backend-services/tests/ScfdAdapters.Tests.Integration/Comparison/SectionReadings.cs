using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Represents what one broker left of a section: at the origin, in the store and in the run history.</summary>
internal sealed record SectionReadings
{
    /// <summary>Gets the requested URLs, robots and redirect hops included, in order.</summary>
    internal required string[] Requests { get; init; }

    /// <summary>Gets the captures the broker returned to the engine, as <see cref="Text"/> writes them.</summary>
    internal required string[] Returned { get; init; }

    /// <summary>Gets the stored captures: identity, addresses, status, size, hashes of bytes and content, warnings.</summary>
    internal required string[] Captures { get; init; }

    /// <summary>Gets the revisions of the posts, with their link's state and the fields each one changed.</summary>
    internal required string[] Revisions { get; init; }

    /// <summary>Gets the resolved fields of the posts.</summary>
    internal required string[] Fields { get; init; }

    /// <summary>Gets the listed items with their state and failed reads.</summary>
    internal required string[] Listed { get; init; }

    /// <summary>Gets the listing pages the walk queued.</summary>
    internal required string[] Pages { get; init; }

    /// <summary>Gets the attempts: target, state, outcome, category, message and wait.</summary>
    internal required string[] Attempts { get; init; }

    /// <summary>Gets the HTTP status and the operations each attempt recorded.</summary>
    internal required string[] Traces { get; init; }

    /// <summary>Gets the runs with their end and counts.</summary>
    internal required string[] Runs { get; init; }

    /// <summary>Gets the status and the operations of a target's one attempt.</summary>
    /// <param name="target">The target.</param>
    internal string TraceOf(string target)
    {
        return Traces.Select(trace => trace.Split(' ', 3)).Single(trace => trace[1] == target)[2];
    }

    /// <summary>Writes a capture as text, bytes included and its time aside.</summary>
    /// <param name="capture">The capture.</param>
    internal static string Text(Capture capture)
    {
        return JsonSerializer.Serialize(capture with { CapturedAtUtc = default });
    }
}
