namespace Scfd.Api.Media.Models;

/// <summary>Represents what one read of the store found for the sources an assets report lists.</summary>
internal sealed record AssetsReportModel
{
    /// <summary>Gets when the read ran, by the application's clock.</summary>
    public required DateTimeOffset ReadAt { get; init; }

    /// <summary>Gets the listed sources, in report order.</summary>
    public required IReadOnlyList<SourceAssetsModel> Sources { get; init; }

    /// <summary>Gets what the store holds across every listed source, a post linked to several counting once.</summary>
    public required AssetsModel All { get; init; }
}
