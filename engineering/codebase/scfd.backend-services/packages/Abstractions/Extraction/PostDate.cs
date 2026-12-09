namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents a date a post states, with its meaning, precision and the text it came from.</summary>
public sealed record PostDate
{
    /// <summary>Gets what the date means.</summary>
    public required DateRoleType RoleType { get; init; }

    /// <summary>Gets the date's value.</summary>
    /// <remarks>The value uses partial ISO 8601. A date without a year uses a form such as <c>--03-14</c>.</remarks>
    public required string Value { get; init; }

    /// <summary>Gets the end of a range, in the same form.</summary>
    public string? End { get; init; }

    /// <summary>Gets the finest unit the value states.</summary>
    public required DatePrecisionLevel PrecisionLevel { get; init; }

    /// <summary>Gets the text the date was read from.</summary>
    public string? Raw { get; init; }

    /// <summary>Gets whether the year was inferred rather than stated.</summary>
    public bool IsYearInferred { get; init; }

    /// <summary>Gets, for a <see cref="DateRoleType.Deadline"/>, whether the call it closes is open, closed or unknown as the
    /// source states it; null for other roles.</summary>
    public CallStatus? Status { get; init; }

    /// <summary>Gets whether the date was stated or estimated.</summary>
    /// <remarks>Read a null value as <see cref="DateCertaintyType.Stated"/>.</remarks>
    public DateCertaintyType? CertaintyType { get; init; }
}
