namespace WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;

/// <summary>Refers to the value that determines the order of saved search results.</summary>
public enum PostSearchSortType
{
    /// <summary>Highest relevance score first.</summary>
    Relevance,

    /// <summary>Most recently published first.</summary>
    PostDate,

    /// <summary>Most recently first collected first.</summary>
    CollectedDate,

    /// <summary>Earliest matching event start first.</summary>
    EventDate,
}
