using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace Scfd.Tests.Unit.Store;

/// <summary>The model <see cref="ScfdDbContext"/> builds for composed sources: one table, one entity per source.</summary>
public sealed class ContentSourceCategoryModelTests
{
    private const string Table = "content_source_categories";

    private static readonly ContentSourceKey OlxKey = new(OlxConstants.SourceKey);
    private static readonly ContentSourceKey StageKey = new("stage_source");

    [Fact]
    public void Model_ShouldMapNoCategoryEntity_WhenNoSourceIsComposed()
    {
        var model = ModelOf(_ => { });

        model.FindEntityType(typeof(ContentSourceCategoryEntity)).Should().BeNull("an abstract root with no derived type cannot be materialized");
    }

    [Fact]
    public void Model_ShouldKeepEverySourceInOneTableTellingRowsApartByTheSourceKey()
    {
        var model = ModelOf(services => services
            .AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey)
            .AddScfdContentSourceCategories<StageExternalType>(StageKey));

        var root = model.FindEntityType(typeof(ContentSourceCategoryEntity))!;
        var olx = model.FindEntityType(typeof(ContentSourceCategoryEntity<OlxExternalCategoryType>))!;
        var stage = model.FindEntityType(typeof(ContentSourceCategoryEntity<StageExternalType>))!;

        root.GetTableName().Should().Be(Table);
        root.GetSchema().Should().Be("scfd");
        olx.BaseType.Should().Be(root);
        stage.BaseType.Should().Be(root);
        olx.GetTableName().Should().Be(Table);
        stage.GetTableName().Should().Be(Table);
        root.FindDiscriminatorProperty()!.Name.Should().Be(nameof(ContentSourceCategoryEntity.ContentSourceKey));
        root.FindMember(nameof(ContentSourceCategoryEntity.Key)).Should().BeNull("the key combines two mapped columns");
        olx.GetDiscriminatorValue().Should().Be(OlxKey);
        stage.GetDiscriminatorValue().Should().Be(StageKey);
    }

    [Fact]
    public void Model_ShouldGiveEachClosedTypeTheExternalColumnOfItsEnum_AsRequiredWithNoIndex()
    {
        var model = ModelOf(services => services
            .AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey)
            .AddScfdContentSourceCategories<StageExternalType>(StageKey));
        var table = StoreObjectIdentifier.Table(Table, "scfd");

        foreach (var closed in new[]
        {
            typeof(ContentSourceCategoryEntity<OlxExternalCategoryType>),
            typeof(ContentSourceCategoryEntity<StageExternalType>),
        })
        {
            var entity = model.FindEntityType(closed)!;
            var external = entity.FindProperty("External")!;

            entity.GetDeclaredProperties().Select(property => property.Name).Should().Equal("External");
            external.GetColumnName(table).Should().Be("external_key");
            external.IsNullable.Should().BeFalse();
            external.GetValueConverter()!.ProviderClrType.Should().Be<string>();
            entity.GetIndexes().Should().OnlyContain(index => !index.IsUnique && index.Properties.Single().Name == nameof(ContentSourceCategoryEntity.ContentSourceId), "the unique constraints are declared in the migration alone");
        }

        model.FindEntityType(typeof(ContentSourceCategoryEntity))!.GetIndexes().Should().OnlyContain(index => !index.IsUnique && index.Properties.Single().Name == nameof(ContentSourceCategoryEntity.ContentSourceId));
    }

    [Fact]
    public void Model_ShouldNameTheColumnsOfTheRoot()
    {
        var model = ModelOf(services => services.AddScfdContentSourceCategories<StageExternalType>(StageKey));
        var table = StoreObjectIdentifier.Table(Table, "scfd");
        var root = model.FindEntityType(typeof(ContentSourceCategoryEntity))!;

        root.GetProperties().Select(property => property.GetColumnName(table)).Should().BeEquivalentTo(
            "id", "content_source_id", "content_source_key", "category_set_key", "route", "created_at", "updated_at");
        root.FindProperty(nameof(ContentSourceCategoryEntity.ContentSourceKey))!.GetMaxLength().Should().Be(ContentSourceKey.MaxLength);
    }

    [Fact]
    public void ExternalColumn_ShouldKeepTheMemberNameInSnakeCase_AndRefuseAnUnknownKey()
    {
        var model = ModelOf(services => services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey));
        var converter = model.FindEntityType(typeof(ContentSourceCategoryEntity<OlxExternalCategoryType>))!
            .FindProperty("External")!.GetValueConverter()!;

        converter.ConvertToProvider(OlxExternalCategoryType.RealEstateApartmentsLongTermRent).Should().Be("real_estate_apartments_long_term_rent");
        converter.ConvertFromProvider("real_estate_apartments_long_term_rent").Should().Be(OlxExternalCategoryType.RealEstateApartmentsLongTermRent);

        var unknown = () => converter.ConvertFromProvider("removed_member");

        unknown.Should().Throw<InvalidOperationException>().WithMessage("*removed_member*");
    }

    [Fact]
    public void Model_ShouldDifferPerSetOfSources_WhenTwoHostsShareTheProcess()
    {
        var olxOnly = ModelOf(services => services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey));
        var both = ModelOf(services => services
            .AddScfdContentSourceCategories<StageExternalType>(StageKey)
            .AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey));
        var none = ModelOf(_ => { });

        olxOnly.FindEntityType(typeof(ContentSourceCategoryEntity<StageExternalType>)).Should().BeNull();
        both.FindEntityType(typeof(ContentSourceCategoryEntity<StageExternalType>)).Should().NotBeNull();
        both.FindEntityType(typeof(ContentSourceCategoryEntity<OlxExternalCategoryType>)).Should().NotBeNull();
        none.FindEntityType(typeof(ContentSourceCategoryEntity)).Should().BeNull();
    }

    [Fact]
    public void Model_ShouldDifferPerEnum_WhenTwoHostsShareTheProcessAndTheKey()
    {
        var olx = ModelOf(services => services.AddScfdContentSourceCategories<OlxExternalCategoryType>(StageKey));
        var stage = ModelOf(services => services.AddScfdContentSourceCategories<StageExternalType>(StageKey));

        olx.FindEntityType(typeof(ContentSourceCategoryEntity<OlxExternalCategoryType>)).Should().NotBeNull();
        olx.FindEntityType(typeof(ContentSourceCategoryEntity<StageExternalType>)).Should().BeNull();
        stage.FindEntityType(typeof(ContentSourceCategoryEntity<StageExternalType>)).Should().NotBeNull();
        stage.FindEntityType(typeof(ContentSourceCategoryEntity<OlxExternalCategoryType>)).Should().BeNull();
    }

    [Fact]
    public void AddScfdContentSourceCategories_ShouldRefuseOneKeyWithTwoEnums_NamingTheKeyAndBoth()
    {
        var services = new ServiceCollection();
        services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey);

        var conflicting = () => services.AddScfdContentSourceCategories<StageExternalType>(OlxKey);

        conflicting.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(OlxConstants.SourceKey).And.Contain(nameof(OlxExternalCategoryType)).And.Contain(nameof(StageExternalType));
        services.Count(descriptor => descriptor.ServiceType == typeof(IScfdModelContribution)).Should().Be(1);
    }

    [Fact]
    public void AddScfdContentSourceCategories_ShouldRefuseOneEnumUnderTwoKeys_NamingTheEnumAndBoth()
    {
        var services = new ServiceCollection();
        services.AddScfdContentSourceCategories<StageExternalType>(StageKey);

        var conflicting = () => services.AddScfdContentSourceCategories<StageExternalType>(OlxKey);

        conflicting.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(StageExternalType)).And.Contain(StageKey.Value).And.Contain(OlxKey.Value);
        services.Count(descriptor => descriptor.ServiceType == typeof(IScfdModelContribution)).Should().Be(1);
    }

    [Fact]
    public void Model_ShouldRefuseConflictingContributions_WhenTheyBypassTheRegistration()
    {
        var conflicting = () => ContextOf(new ContentSourceCategoryContribution<OlxExternalCategoryType>(StageKey),
            new ContentSourceCategoryContribution<StageExternalType>(StageKey)).Model;

        conflicting.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(StageKey.Value).And.Contain(nameof(OlxExternalCategoryType)).And.Contain(nameof(StageExternalType));
    }

    [Fact]
    public void ModelCacheKey_ShouldBeTheSortedSourceKeys_NotTheOrderTheyWereComposedIn()
    {
        var factory = new ScfdModelCacheKeyFactory();
        var olx = new ContentSourceCategoryContribution<OlxExternalCategoryType>(OlxKey);
        var stage = new ContentSourceCategoryContribution<StageExternalType>(StageKey);

        var olxThenStage = factory.Create(ContextOf(olx, stage), designTime: false);
        var stageThenOlx = factory.Create(ContextOf(stage, olx), designTime: false);

        stageThenOlx.Should().Be(olxThenStage);
        factory.Create(ContextOf(olx), designTime: false).Should().NotBe(olxThenStage);
        factory.Create(ContextOf(), designTime: false).Should().NotBe(factory.Create(ContextOf(olx), designTime: false));
        factory.Create(ContextOf(new ContentSourceCategoryContribution<StageExternalType>(OlxKey)), designTime: false)
            .Should().NotBe(factory.Create(ContextOf(new ContentSourceCategoryContribution<OlxExternalCategoryType>(OlxKey)), designTime: false));
        factory.Create(ContextOf(olx, stage), designTime: true).Should().NotBe(olxThenStage);
    }

    [Fact]
    public void AddScfdContentSourceCategories_ShouldRegisterOneContributionPerSource()
    {
        var services = new ServiceCollection();

        services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey);
        services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey);
        services.AddScfdContentSourceCategories<StageExternalType>(StageKey);

        services.Where(descriptor => descriptor.ServiceType == typeof(IScfdModelContribution)).Should().HaveCount(2);
        services.BuildServiceProvider().GetServices<IScfdModelContribution>().Select(contribution => contribution.Key)
            .Should().BeEquivalentTo(OlxConstants.SourceKey, StageKey.Value);
    }

    [Fact]
    public void AddScfdContentSourceCategories_ShouldRefuseNoServices()
    {
        var noServices = () => ((IServiceCollection)null!).AddScfdContentSourceCategories<StageExternalType>(StageKey);

        noServices.Should().Throw<ArgumentNullException>();
    }

    /// <summary>Builds the model of a host composed as given, over no database: the model needs no connection.</summary>
    private static IModel ModelOf(Action<IServiceCollection> compose)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = "Host=127.0.0.1;Port=1;Database=unused;Timeout=1");
        compose(services);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();

        return db.GetService<IDesignTimeModel>().Model;
    }

    private static ScfdDbContext ContextOf(params IScfdModelContribution[] contributions)
    {
        return new(new DbContextOptionsBuilder<ScfdDbContext>().UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Timeout=1").Options, contributions);
    }

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    public enum StageExternalType
    {
        [EnumRoute("/concerts/")]
        Concerts = 1,

        [EnumRoute("/theatre/")]
        Theatre,
    }
}
