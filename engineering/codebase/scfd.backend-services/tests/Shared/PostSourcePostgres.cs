namespace Scfd.Tests.Shared;

/// <summary>Hands the source tiers a fresh database on the assembly's shared PostgreSQL server.</summary>
public static class PostSourcePostgres
{
    /// <summary>Returns the connection string of a database that does not exist yet; SCFD's boot creates it.</summary>
    public static async Task<string> NewDatabaseAsync() => (await PostgresServer.SharedAsync()).NewDatabase("sources");
}
