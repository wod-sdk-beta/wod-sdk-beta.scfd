namespace WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;

/// <summary>Refers to the value that determines the order of saved search results.</summary>
public enum PostSearchSort
{
    /// <summary>Highest relevance score first.</summary>
    Relevance,

    /// <summary>Most recently published first.</summary>
    PostDate,

    /// <summary>Most recently first harvested first.</summary>
    HarvestDate,

    /// <summary>Earliest matching event start first.</summary>
    EventDate,
}
