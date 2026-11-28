using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Search;

/// <summary>Filters and orders results on one date field using inclusive calendar days.</summary>
/// <param name="Type">The required date field to use.</param>
/// <param name="Start">The first day in the window, when supplied.</param>
/// <param name="End">The last day in the window, when supplied.</param>
public sealed record PostSearchDateFilter(PostSearchDateType? Type, DateOnly? Start = null, DateOnly? End = null);
