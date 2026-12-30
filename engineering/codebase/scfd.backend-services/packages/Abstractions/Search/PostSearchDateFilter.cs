using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents an inclusive calendar-day range over a post date field.</summary>
/// <param name="Type">The required date field to use.</param>
/// <param name="Start">The first day in the window, when supplied.</param>
/// <param name="End">The last day in the window, when supplied.</param>
public sealed record PostSearchDateFilter(
    PostSearchDateType? Type,
    DateOnly? Start = null,
    DateOnly? End = null);
