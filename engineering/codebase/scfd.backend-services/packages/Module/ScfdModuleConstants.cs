namespace WoW.Two.Sdk.Beta.Be.Scfd.Module;

/// <summary>Holds the names the module registers under, so a Form 1 host's own registrations never collide.</summary>
public static class ScfdModuleConstants
{
    /// <summary>Holds the module's migration set; its history lives in <c>scfd_migration_history</c>.</summary>
    public const string MigrationSetName = "scfd";

    /// <summary>Holds the set's name before the SCFD rename.</summary>
    public const string FormerMigrationSetName = "harvest";

    /// <summary>Holds the key of the module's keyed services; equal to <see cref="MigrationSetName"/>.</summary>
    public const string ServiceKey = MigrationSetName;
}
