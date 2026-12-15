namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Refers to the effect of an upsert on a stored row.</summary>
public enum UpsertActionType
{
    /// <summary>Refers to creating a row for a new key.</summary>
    Inserted,

    /// <summary>Refers to changing an existing row.</summary>
    Updated,

    /// <summary>Refers to retaining a matching row without updating it or its audit timestamps.</summary>
    Unchanged,
}
