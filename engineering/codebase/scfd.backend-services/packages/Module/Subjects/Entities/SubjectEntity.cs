using System.Text.Json.Nodes;
using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

/// <summary>Represents a subject: an event or a listing that posts resolve into, with its names, facts, status and seen window.</summary>
internal sealed record SubjectEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the subject's type: event or listing.</summary>
    public required string SubjectType { get; set; }

    /// <summary>Gets or sets the subject's canonical name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the canonical name's normalized key.</summary>
    public required string NameKey { get; set; }

    /// <summary>Gets or sets the other names the subject goes by.</summary>
    public List<string> Aliases { get; set; } = [];

    /// <summary>Gets or sets the aliases' normalized keys.</summary>
    public List<string> AliasKeys { get; set; } = [];

    /// <summary>Gets or sets the subject's primary domain, when it has one.</summary>
    public string? PrimaryDomain { get; set; }

    /// <summary>Gets or sets the facts the subject's posts state.</summary>
    public JsonObject Facts { get; set; } = new();

    /// <summary>Gets or sets the subject's status.</summary>
    public SubjectStatus Status { get; set; } = SubjectStatus.Active;

    /// <summary>Gets or sets the event's cadence.</summary>
    public string Cadence { get; set; } = "unknown";

    /// <summary>Gets or sets how sure the cadence is.</summary>
    public decimal CadenceConfidence { get; set; }

    /// <summary>Gets or sets when the first post about the subject was seen.</summary>
    public required DateTimeOffset FirstSeenAt { get; set; }

    /// <summary>Gets or sets when the last change to a post about the subject was seen.</summary>
    public required DateTimeOffset LastSeenAt { get; set; }

    /// <summary>Gets or sets the subject this one was merged into, when it was.</summary>
    public Guid? MergedInto { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
