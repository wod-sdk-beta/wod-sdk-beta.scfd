namespace Scfd.Tests.Shared;

/// <summary>Hands the source tiers a fresh database on the assembly's shared PostgreSQL server.</summary>
public static class ContentSourcePostgres
{
    /// <summary>Returns a private copy of the SCFD schema for a source fixture.</summary>
    public static Task<TestDatabase> NewDatabaseAsync()
    {
        return ScfdTestDatabase.CreateMigratedAsync("sources");
    }
}
