namespace WoW.Two.Sdk.Beta.Be.Scfd.Module;

/// <summary>Holds the names the module registers under, so a Form 1 host's own registrations never collide.</summary>
public static class ScfdModuleConstants
{
    /// <summary>Holds the module's migration set; its history lives in <c>scfd_migration_history</c>.</summary>
    public const string MigrationSetName = "scfd";

    /// <summary>Holds the name the set ran under before the SCFD rename; the migrator moves that name's history tables to
    /// <see cref="MigrationSetName"/>'s on its first locked run, so a database keeps what it applied.</summary>
    public const string FormerMigrationSetName = "harvest";

    /// <summary>Holds the key of the module's own keyed services: its Npgsql data source and connection factory. It equals
    /// <see cref="MigrationSetName"/>, because the migrator opens a set's connections from the factory keyed by its name.</summary>
    public const string ServiceKey = MigrationSetName;
}
