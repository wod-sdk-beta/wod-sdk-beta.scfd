using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Npgsql.NameTranslation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Maps the schema's native enum types (054) on the module's data source and on its EF context, with one
/// snake_case label translation for both.</summary>
internal static class ScfdEnumMappings
{
    private const string Family = "post_source_family";
    private const string Posture = "post_source_posture";
    private const string Permission = "post_source_permission";
    private const string RobotsPolicyTypeName = "robots_policy_type";
    private const string PostSourceStatusName = "post_source_status";

    private static readonly NpgsqlSnakeCaseNameTranslator Labels = new();

    /// <summary>Builds a data source that reads and writes the enum types as their CLR enums.</summary>
    /// <param name="connectionString">The store's connection string.</param>
    public static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        builder.MapEnum<PostSourceFamily>(Qualified(Family), Labels);
        builder.MapEnum<PostSourcePosture>(Qualified(Posture), Labels);
        builder.MapEnum<PostSourcePermission>(Qualified(Permission), Labels);
        builder.MapEnum<RobotsPolicyType>(Qualified(RobotsPolicyTypeName), Labels);
        builder.MapEnum<PostSourceStatus>(Qualified(PostSourceStatusName), Labels);
        return builder.Build();
    }

    /// <summary>Maps the same types on EF, which does not infer them from an external data source.</summary>
    /// <param name="npgsql">The context's Npgsql options.</param>
    public static void MapOnContext(NpgsqlDbContextOptionsBuilder npgsql)
    {
        npgsql.MapEnum<PostSourceFamily>(Family, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<PostSourcePosture>(Posture, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<PostSourcePermission>(Permission, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<RobotsPolicyType>(RobotsPolicyTypeName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<PostSourceStatus>(PostSourceStatusName, ScfdDbContext.Schema, Labels);
    }

    private static string Qualified(string type) => $"{ScfdDbContext.Schema}.{type}";
}
