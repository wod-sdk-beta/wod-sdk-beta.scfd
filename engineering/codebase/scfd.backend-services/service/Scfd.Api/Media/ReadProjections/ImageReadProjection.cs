namespace Scfd.Api.Media.ReadProjections;

/// <summary>Represents one grouped read of a source's image copies: jobs by state, sizes and the favicon.</summary>
internal sealed record ImageReadProjection(
    long Jobs,
    long Copied,
    long Due,
    long Deferred,
    long Sized,
    long Unsized,
    long? Total,
    long? Min,
    long? Median,
    long? Max,
    bool? IsFavicon);
