using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Npgsql.NameTranslation;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Maps the native enum types on the data source and on EF.</summary>
internal static class ScfdEnumMappings
{
    private const string PlatformInstanceTypeName = "platform_instance_type";
    private const string ReadMethodName = "content_source_read_method";
    private const string RobotsPolicyTypeName = "robots_policy_type";
    private const string ContentSourceStatusName = "content_source_status";

    private static readonly NpgsqlSnakeCaseNameTranslator Labels = new();

    /// <summary>Builds a data source that reads and writes the enum types as their CLR enums.</summary>
    /// <param name="connectionString">The store's connection string.</param>
    public static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        builder.MapEnum<PlatformInstanceType>(Qualified(PlatformInstanceTypeName), Labels);
        builder.MapEnum<ContentSourceReadMethod>(Qualified(ReadMethodName), Labels);
        builder.MapEnum<RobotsPolicyType>(Qualified(RobotsPolicyTypeName), Labels);
        builder.MapEnum<ContentSourceStatus>(Qualified(ContentSourceStatusName), Labels);
        return builder.Build();
    }

    /// <summary>Maps the same types on EF, which does not infer them from an external data source.</summary>
    /// <param name="npgsql">The context's Npgsql options.</param>
    public static void MapOnContext(NpgsqlDbContextOptionsBuilder npgsql)
    {
        npgsql.MapEnum<PlatformInstanceType>(PlatformInstanceTypeName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<ContentSourceReadMethod>(ReadMethodName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<RobotsPolicyType>(RobotsPolicyTypeName, ScfdDbContext.Schema, Labels);
        npgsql.MapEnum<ContentSourceStatus>(ContentSourceStatusName, ScfdDbContext.Schema, Labels);
    }

    private static string Qualified(string type) => $"{ScfdDbContext.Schema}.{type}";
}
