using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents one subject a search finds: who it is, the years it has something for and its counts.</summary>
public sealed record SubjectSummaryModel
{
    /// <summary>Gets the subject's id.</summary>
    public required Guid Id { get; init; }


    /// <summary>Gets its type.</summary>
    public required SubjectType SubjectType { get; init; }

    /// <summary>Gets its canonical English name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the other names sources gave it, in their languages.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>Gets its primary taxonomy node, such as <c>style-fashion/womens-fashion</c>.</summary>
    public string? PrimaryDomain { get; init; }

    /// <summary>Gets the label of <see cref="PrimaryDomain"/>.</summary>
    public LocalizedText? PrimaryDomainLabel { get; init; }

    /// <summary>Gets its status: <c>active</c>, or <c>sold</c> or <c>withdrawn</c> for a listing.</summary>
    public required SubjectStatus Status { get; init; }

    /// <summary>Gets how often an event runs.</summary>
    public required CadenceType CadenceType { get; init; }

    /// <summary>Gets how similar its name or an alias is to the query, 0 to 1; null without a query.</summary>
    public decimal? Score { get; init; }

    /// <summary>Gets the years it has an occurrence or a bound post in, earliest first.</summary>
    public required IReadOnlyList<SubjectYearSummaryModel> Years { get; init; }

    /// <summary>Gets the predicted next start, when the cadence predicts one.</summary>
    public DateOnly? Predicted { get; init; }

    /// <summary>Gets how many real occurrences it has.</summary>
    public long Occurrences { get; init; }

    /// <summary>Gets how many surviving posts bind to it.</summary>
    public long Posts { get; init; }

    /// <summary>Gets how many sources published those posts.</summary>
    public long ContentSources { get; init; }

    /// <summary>Gets when a post last bound to it.</summary>
    public required DateTimeOffset LastSeenAtUtc { get; init; }

    /// <summary>Gets when its last surviving post was found gone; null while one is not gone, or with none.</summary>
    public DateTimeOffset? GoneAtUtc { get; init; }
}
