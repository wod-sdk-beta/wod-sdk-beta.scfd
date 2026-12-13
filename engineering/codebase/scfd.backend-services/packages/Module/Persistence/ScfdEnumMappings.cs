using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Npgsql.NameTranslation;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Maps the native enum types on the data source and on EF.</summary>
internal static class ScfdEnumMappings
{
    private const string Permission = "post_source_permission";
    private const string TypeName = "post_source_type";
    private const string ReadMethodName = "post_source_read_method";
    private const string RobotsPolicyTypeName = "robots_policy_type";
    private const string PostSourceStatusName = "post_source_status";

    private static readonly NpgsqlSnakeCaseNameTranslator Labels = new();

    /// <summary>Builds a data source that reads and writes the enum types as their CLR enums.</summary>
    /// <param name="connectionString">The store's connection string.</param>
    public static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        builder.MapEnum<PostSourcePermission>(Qualified(Permission), Labels);
        builder.MapEnum<PostSourceType>(Qualified(TypeName), Labels);
        builder.MapEnum<ContentSourceReadMethod>(Qualified(ReadMethodName), Labels);
        builder.MapEnum<RobotsPolicyType>(Qualified(RobotsPolicyTypeName), Labels);
        builder.MapEnum<PostSourceStatus>(Qualified(PostSourceStatusName), Labels);
        return builder.Build();
    }

    /// <summary>Maps the same types on EF, which does not infer them from an external data source.</summary>
    /// <param name="npgsql">The context's Npgsql options.</param>
    public static void MapOnContext(NpgsqlDbContextOptionsBuilder npgsql)
    {
        npgsql.MapEnum<PostSourcePermission>(Permission, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<PostSourceType>(TypeName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<ContentSourceReadMethod>(ReadMethodName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<RobotsPolicyType>(RobotsPolicyTypeName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<PostSourceStatus>(PostSourceStatusName, ScfdDbContext.Schema, Labels);
    }

    private static string Qualified(string type) => $"{ScfdDbContext.Schema}.{type}";
}
