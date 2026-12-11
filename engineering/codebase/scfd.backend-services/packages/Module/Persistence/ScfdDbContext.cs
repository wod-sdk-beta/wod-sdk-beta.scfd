using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>The SCFD module's context: a pure mapper over the SQL-owned schema in <c>Migrations/</c>.</summary>
/// <remarks>Internal: consumers reach the store through the contract's brokers, never its tables.</remarks>
/// <param name="options">The context options, configured by <c>AddScfd</c>.</param>
internal sealed class ScfdDbContext(DbContextOptions<ScfdDbContext> options) : DbContext(options)
{
    /// <summary>Holds the Postgres schema every SCFD table lives in (032-scfd-schema).</summary>
    public const string Schema = "scfd";

    #region Sources

    /// <summary>Holds the table of the Sources family's <see cref="ContentPublisherEntity"/>.</summary>
    private const string PostPublishersTable = "post_publishers";

    public DbSet<ContentPublisherEntity> PostPublishers => Set<ContentPublisherEntity>();

    public DbSet<PostSourceEntity> PostSources => Set<PostSourceEntity>();

    public DbSet<CatalogRecordEntity> CatalogRecords => Set<CatalogRecordEntity>();

    #endregion

    #region Source collection

    public DbSet<PipelineEntity> Pipelines => Set<PipelineEntity>();

    public DbSet<ScheduleEntity> Schedules => Set<ScheduleEntity>();

    #endregion

    #region Access

    public DbSet<CheckPolicyEntity> CheckPolicies => Set<CheckPolicyEntity>();

    public DbSet<TenantEntity> Tenants => Set<TenantEntity>();

    public DbSet<ApiKeyEntity> ApiKeys => Set<ApiKeyEntity>();

    #endregion

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        var checkPolicy = modelBuilder.Entity<CheckPolicyEntity>().ToTable(CheckPolicyEntity.TableName);
        checkPolicy.HasKey(row => row.Id);

        var publisher = modelBuilder.Entity<ContentPublisherEntity>().ToTable(PostPublishersTable);
        publisher.HasKey(row => row.Id);
        publisher.Property(row => row.Key).HasConversion(organizationKey => organizationKey.Value, text => new OrganizationKey(text)).HasMaxLength(OrganizationKey.MaxLength);
        publisher.Property(row => row.Name).HasMaxLength(ContentPublisherConstants.MaxNameLength);
        publisher.Property(row => row.Description).HasMaxLength(ContentPublisherConstants.MaxDescriptionLength);

        var source = modelBuilder.Entity<PostSourceEntity>().ToTable("post_sources");
        source.HasKey(row => row.Id);
        source.Property(row => row.Key).HasMaxLength(ContentSourceKey.MaxLength);
        source.Property(row => row.Url).HasMaxLength(ContentSourceConstants.MaxUrlLength);
        source.Property(row => row.Name).HasMaxLength(ContentSourceConstants.MaxNameLength);
        source.Property(row => row.ModelProcessingModeType).HasConversion(Text<ModelProcessingModeType>());
        Jsonb(source.Property(row => row.CapabilityPolicy));

        var catalog = modelBuilder.Entity<CatalogRecordEntity>().ToTable(CatalogRecordEntity.TableName);
        catalog.HasKey(row => row.Key);

        var pipeline = modelBuilder.Entity<PipelineEntity>().ToTable(PipelineEntity.TableName);
        pipeline.HasKey(row => row.Id);
        pipeline.Property(row => row.PostSourceId).HasColumnName("post_source_id");
        pipeline.HasOne<PostSourceEntity>().WithMany().HasForeignKey(row => row.PostSourceId);
        pipeline.Property(row => row.Status).HasConversion(Text<PipelineStatus>());
        pipeline.Property(row => row.PauseReasonType).HasConversion(Text<PipelinePauseReasonType>());
        pipeline.Property(row => row.AiModeType).HasConversion(Text<AiModeType>());
        Jsonb(pipeline.Property(row => row.Scope));
        Jsonb(pipeline.Property(row => row.Limits));
        Jsonb(pipeline.Property(row => row.StepOverrides));

        var schedule = modelBuilder.Entity<ScheduleEntity>().ToTable(ScheduleEntity.TableName);
        schedule.HasKey(row => row.Id);
        schedule.Property(row => row.Type).HasConversion(Text<WorkType>());
        schedule.Property(row => row.ModeType).HasConversion(Text<ScheduleModeType>());
        schedule.Property(row => row.StageOptions).HasColumnType("jsonb");

        var tenant = modelBuilder.Entity<TenantEntity>().ToTable(TenantEntity.TableName);
        tenant.HasKey(row => row.Id);
        tenant.Property(row => row.Status).HasConversion(Text<TenantStatus>());

        var key = modelBuilder.Entity<ApiKeyEntity>().ToTable(ApiKeyEntity.TableName);
        key.HasKey(row => row.Id);
    }

    /// <summary>Converts an enum to the schema's snake_case text; native enum columns need none.</summary>
    private static ValueConverter<TEnum, string> Text<TEnum>() where TEnum : struct, Enum =>
        new(value => SnakeCaseEnum<TEnum>.ToText(value), text => SnakeCaseEnum<TEnum>.Parse(text));

    /// <summary>Maps a JSON text property onto a jsonb column.</summary>
    private static void Jsonb(PropertyBuilder<string> property) => property.HasColumnType("jsonb");
}
