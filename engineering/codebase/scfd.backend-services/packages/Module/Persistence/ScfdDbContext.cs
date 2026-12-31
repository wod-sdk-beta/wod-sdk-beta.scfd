using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Provides the SCFD module's context: a pure mapper over the SQL-owned schema.</summary>
/// <remarks>Internal: consumers reach the store through the contract's brokers, never its tables.</remarks>
/// <param name="options">The context options, configured by <c>AddScfd</c>.</param>
/// <param name="contributions">The entity types hosts compose in; none when the host composes none.</param>
/// <param name="declarations">The registered content packages, whose category bindings add contributions.</param>
internal sealed class ScfdDbContext(
    DbContextOptions<ScfdDbContext> options,
    IEnumerable<IScfdModelContribution> contributions,
    IEnumerable<ContentPackageDeclaration>? declarations = null) : DbContext(options)
{
    /// <summary>Holds the Postgres schema every SCFD table lives in.</summary>
    public const string Schema = "scfd";

    private readonly IScfdModelContribution[] _modelContributions = [.. contributions.Concat(ScfdModelContributions.FromBindings(declarations ?? []))
        .DistinctBy(contribution => (contribution.Key, contribution.ExternalType))
        .OrderBy(contribution => contribution.Key, StringComparer.Ordinal).ThenBy(contribution => contribution.ExternalType.AssemblyQualifiedName, StringComparer.Ordinal)];

    /// <summary>Gets the source keys and enums of the contributions the model holds, sorted and joined.</summary>
    public string ContributionSet => string.Join(',', _modelContributions.Select(contribution => $"{contribution.Key}={contribution.ExternalType.AssemblyQualifiedName}"));

    /// <summary>Gets the key of the source the host composed for an external enum.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <exception cref="InvalidOperationException">No source is composed for the enum.</exception>
    public ContentSourceKey SourceOf<TExternal>() where TExternal : struct, Enum =>
        _modelContributions.FirstOrDefault(contribution => contribution.ExternalType == typeof(TExternal)) is { } found
            ? new ContentSourceKey(found.Key)
            : throw new InvalidOperationException($"No content source is composed for the enum {typeof(TExternal).FullName}.");

    #region Sources

    public DbSet<ContentPublisherEntity> ContentPublishers => Set<ContentPublisherEntity>();

    public DbSet<ContentSourceEntity> ContentSources => Set<ContentSourceEntity>();

    public DbSet<ContentSourceSettingsEntity> ContentSourceSettings => Set<ContentSourceSettingsEntity>();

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

        modelBuilder.ApplyConfiguration(new ContentPublisherEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ContentSourceEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ContentSourceSettingsEntityConfiguration());

        var catalog = modelBuilder.Entity<CatalogRecordEntity>().ToTable(CatalogRecordEntity.TableName);
        catalog.HasKey(row => row.Key);

        var pipeline = modelBuilder.Entity<PipelineEntity>().ToTable(PipelineEntity.TableName);
        pipeline.HasKey(row => row.Id);
        pipeline.Property(row => row.ContentSourceId).HasColumnName("content_source_id");
        pipeline.HasOne<ContentSourceEntity>()
            .WithMany()
            .HasForeignKey(row => row.ContentSourceId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("fk_pipelines_content_source");
        pipeline.Property(row => row.Status).HasConversion(ScfdValueConverters.Text<PipelineStatus>());
        pipeline.Property(row => row.PauseReasonType).HasConversion(ScfdValueConverters.Text<PipelinePauseReasonType>());
        pipeline.Property(row => row.AiModeType).HasConversion(ScfdValueConverters.Text<AiModeType>());
        Jsonb(pipeline.Property(row => row.Scope));
        Jsonb(pipeline.Property(row => row.Limits));
        Jsonb(pipeline.Property(row => row.StepOverrides));
        pipeline.Property(row => row.Plan).HasColumnType("jsonb");

        var schedule = modelBuilder.Entity<ScheduleEntity>().ToTable(ScheduleEntity.TableName);
        schedule.HasKey(row => row.Id);
        schedule.Property(row => row.Type).HasConversion(ScfdValueConverters.Text<WorkType>());
        schedule.Property(row => row.ModeType).HasConversion(ScfdValueConverters.Text<ScheduleModeType>());
        schedule.Property(row => row.StageOptions).HasColumnType("jsonb");

        var tenant = modelBuilder.Entity<TenantEntity>().ToTable(TenantEntity.TableName);
        tenant.HasKey(row => row.Id);
        tenant.Property(row => row.Status).HasConversion(ScfdValueConverters.Text<TenantStatus>());

        var key = modelBuilder.Entity<ApiKeyEntity>().ToTable(ApiKeyEntity.TableName);
        key.HasKey(row => row.Id);

        MapContentSourceCategories(modelBuilder);
    }

    /// <summary>Maps every source's categories onto one table; each contribution maps its closed type.</summary>
    private void MapContentSourceCategories(ModelBuilder modelBuilder)
    {
        if (_modelContributions.Length == 0)
        {
            modelBuilder.Entity<ContentSourceEntity>().Ignore(row => row.Categories);
            return;
        }

        ScfdModelContributions.EnsureConsistent(_modelContributions);
        modelBuilder.ApplyConfiguration(new ContentSourceCategoryEntityConfiguration());

        foreach (var contribution in _modelContributions)
            contribution.Apply(modelBuilder);
    }

    /// <summary>Maps a JSON text property onto a jsonb column.</summary>
    private static void Jsonb(PropertyBuilder<string> property) => property.HasColumnType("jsonb");
}
