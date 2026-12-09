namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

/// <summary>Refers to the order of a source's posts in the Posts and Processed queries, each newest first.</summary>
public enum PostSourcePostSortType
{
    /// <summary>The publisher's date, falling back to first collected. The default.</summary>
    Posted,

    /// <summary>First collected.</summary>
    Collected,

    /// <summary>When the post went gone at the source; live posts follow the gone ones.</summary>
    Deleted,
}
