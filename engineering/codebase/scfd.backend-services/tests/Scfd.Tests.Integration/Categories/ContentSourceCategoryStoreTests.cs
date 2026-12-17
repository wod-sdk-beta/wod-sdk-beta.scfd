using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.Repositories;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace Scfd.Tests.Integration.Categories;

/// <summary>Two sources' categories in the one table: each closed type reads its own rows.</summary>
public sealed class ContentSourceCategoryStoreTests
{
    private static readonly ContentSourceKey OlxKey = new(OlxConstants.SourceKey);
    private static readonly ContentSourceKey StageKey = new("stage_source");
    private static readonly Guid OlxId = Guid.CreateVersion7();
    private static readonly Guid StageId = Guid.CreateVersion7();

    [Fact]
    public async Task Save_ShouldKeepTheSnakeCaseKeyAndTheRoute_WhenTwoSourcesShareTheTable()
    {
        await using var host = await CategoryHost.StartAsync();

        await host.SaveAsync(db =>
        {
            db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsLongTermRent));
            db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale));
            db.Add(Staged(StageExternalType.Concerts));
        });

        (await host.RowsAsync()).Should().Equal(
            ("olx_uz_website", "real_estate_apartments_long_term_rent", EnumRoutes<OlxExternalCategoryType>.Routes[OlxExternalCategoryType.RealEstateApartmentsLongTermRent]),
            ("olx_uz_website", "real_estate_apartments_sale", EnumRoutes<OlxExternalCategoryType>.Routes[OlxExternalCategoryType.RealEstateApartmentsSale]),
            ("stage_source", "concerts", "/concerts/"));
        var stamped = host.Clock.GetUtcNow().UtcDateTime;
        (await host.ScalarAsync<DateTime>("SELECT created_at FROM scfd.content_source_categories WHERE route = '/concerts/'")).Should().Be(stamped);
        (await host.ScalarAsync<DateTime>("SELECT updated_at FROM scfd.content_source_categories WHERE route = '/concerts/'")).Should().Be(stamped);
    }

    [Fact]
    public async Task Query_ShouldFindRowsByExternal_ThroughTheConverter()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db =>
        {
            db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsLongTermRent));
            db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale));
            db.Add(Olx(OlxExternalCategoryType.RealEstateHousesSale));
            db.Add(Staged(StageExternalType.Concerts));
            db.Add(Staged(StageExternalType.Theatre));
        });
        OlxExternalCategoryType[] wanted = [OlxExternalCategoryType.RealEstateApartmentsSale, OlxExternalCategoryType.RealEstateHousesSale];

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var olx = db.CategoriesOf<OlxExternalCategoryType>();

        (await olx.SingleAsync(row => row.External == OlxExternalCategoryType.RealEstateApartmentsLongTermRent)).Route
            .Should().Be(EnumRoutes<OlxExternalCategoryType>.Routes[OlxExternalCategoryType.RealEstateApartmentsLongTermRent]);
        (await olx.Where(row => wanted.Contains(row.External)).Select(row => row.External).ToListAsync()).Should().BeEquivalentTo(wanted);
        (await olx.CountAsync()).Should().Be(3, "the closed type reads its own source's rows alone");
        (await db.CategoriesOf<StageExternalType>().Select(row => row.External).ToListAsync())
            .Should().BeEquivalentTo([StageExternalType.Concerts, StageExternalType.Theatre]);
    }

    [Fact]
    public async Task RootSet_ShouldReadEverySourcesRowsAsItsOwnClosedType()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db =>
        {
            db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale));
            db.Add(Staged(StageExternalType.Theatre));
        });

        await using var scope = host.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Set<ContentSourceCategoryEntity>().OrderBy(row => row.Route).ToListAsync();

        rows.Should().HaveCount(2);
        rows.OfType<ContentSourceCategoryEntity<OlxExternalCategoryType>>().Single()
            .Should().Match<ContentSourceCategoryEntity<OlxExternalCategoryType>>(row =>
                row.External == OlxExternalCategoryType.RealEstateApartmentsSale && row.ContentSourceKey == OlxKey);
        rows.OfType<ContentSourceCategoryEntity<StageExternalType>>().Single()
            .Should().Match<ContentSourceCategoryEntity<StageExternalType>>(row =>
                row.External == StageExternalType.Theatre && row.ContentSourceKey == StageKey && row.Route == "/theatre/");
    }

    [Fact]
    public async Task Update_ShouldWriteTheNewRouteAndStampTheUpdateTime_WhenTheRouteMoves()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db => db.Add(Staged(StageExternalType.Concerts)));
        host.Clock.Advance(TimeSpan.FromHours(2));

        await host.SaveAsync(async db =>
        {
            var row = await db.CategoriesOf<StageExternalType>().SingleAsync(item => item.External == StageExternalType.Concerts);
            row.Route = "/music/concerts/";
        });

        (await host.ScalarAsync<string>("SELECT route FROM scfd.content_source_categories WHERE external_key = 'concerts'")).Should().Be("/music/concerts/");
        (await host.ScalarAsync<DateTime>("SELECT updated_at FROM scfd.content_source_categories WHERE external_key = 'concerts'")).Should().Be(host.Clock.GetUtcNow().UtcDateTime);
        (await host.ScalarAsync<DateTime>("SELECT created_at FROM scfd.content_source_categories WHERE external_key = 'concerts'")).Should().BeBefore(host.Clock.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task ExecuteDelete_ShouldRemoveAStaleExternalKeyWithoutLoadingIt()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db => db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale)));
        await host.InsertCategoryAsync("olx_uz_website", "removed_member", "/removed/");
        var known = Enum.GetValues<OlxExternalCategoryType>();

        await using var scope = host.Services.CreateAsyncScope();
        var olx = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().CategoriesOf<OlxExternalCategoryType>();

        var load = async () => await olx.ToListAsync();
        await load.Should().ThrowAsync<InvalidOperationException>().WithMessage("*removed_member*");

        (await olx.Where(row => !known.Contains(row.External)).ExecuteDeleteAsync()).Should().Be(1);

        (await host.RowsAsync()).Select(row => row.ExternalKey).Should().Equal("real_estate_apartments_sale");
        (await olx.ToListAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task ExecuteDelete_ShouldRemoveASourceNoHostComposesAnymoreWithoutLoadingIt()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db => db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale)));
        await host.InsertCategoryAsync("gone_source", "whatever", "/gone/");
        ContentSourceKey[] composed = [OlxKey, StageKey];

        await using var scope = host.Services.CreateAsyncScope();
        var root = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Set<ContentSourceCategoryEntity>();

        var load = async () => await root.ToListAsync();
        await load.Should().ThrowAsync<InvalidOperationException>();

        (await root.Where(row => !composed.Contains(row.ContentSourceKey)).ExecuteDeleteAsync()).Should().Be(1);

        (await root.ToListAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Save_ShouldRejectADuplicateRouteOfTheSameSource_ButAllowTheSameRouteUnderAnother()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db => db.Add(Staged(StageExternalType.Concerts)));

        var duplicate = async () => await host.SaveAsync(db => db.Add(Staged(StageExternalType.Theatre) with { Route = "/concerts/" }));

        var failure = (await duplicate.Should().ThrowAsync<DbUpdateException>()).Which;
        failure.InnerException.Should().BeOfType<PostgresException>().Which.Should().Match<PostgresException>(error =>
            error.SqlState == PostgresErrorCodes.UniqueViolation && error.ConstraintName == "ux_content_source_categories_source_route");

        // The constraint is on the pair: another source's row of the same route is no duplicate.
        await host.InsertCategoryAsync("olx_uz_website", "whatever", "/concerts/");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_categories WHERE route = '/concerts/'")).Should().Be(2);
    }

    [Fact]
    public async Task TypedQuery_ShouldReadAndCleanOnlyItsOwnSource_WhenOneSourceIsComposed()
    {
        await using var host = await CategoryHost.StartAsync(composeStage: false);
        await host.SaveAsync(db => db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale)));
        await host.InsertCategoryAsync("stage_source", "concerts", "/concerts/");
        var known = Enum.GetValues<OlxExternalCategoryType>();

        await using var scope = host.Services.CreateAsyncScope();
        var olx = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().CategoriesOf<OlxExternalCategoryType>();

        (await olx.CountAsync()).Should().Be(1, "another source's row in the table is no row of this source");
        (await olx.Where(row => !known.Contains(row.External)).ExecuteDeleteAsync()).Should().Be(0);
        (await host.RowsAsync()).Select(row => row.ContentSourceKey).Should().BeEquivalentTo("olx_uz_website", "stage_source");
    }

    [Fact]
    public async Task Save_ShouldRejectADuplicateMemberOfTheSameSource_ButKeepTheMemberWhenItsRouteMoves()
    {
        await using var host = await CategoryHost.StartAsync();
        await host.SaveAsync(db => db.Add(Staged(StageExternalType.Concerts)));

        var duplicate = async () => await host.SaveAsync(db => db.Add(Staged(StageExternalType.Concerts) with { Route = "/music/concerts/" }));

        var failure = (await duplicate.Should().ThrowAsync<DbUpdateException>()).Which;
        failure.InnerException.Should().BeOfType<PostgresException>().Which.Should().Match<PostgresException>(error =>
            error.SqlState == PostgresErrorCodes.UniqueViolation && error.ConstraintName == "ux_content_source_categories_source_external");

        await host.SaveAsync(async db => (await db.CategoriesOf<StageExternalType>().SingleAsync(row => row.External == StageExternalType.Concerts)).Route = "/music/concerts/");

        (await host.ScalarAsync<string>("SELECT route FROM scfd.content_source_categories WHERE external_key = 'concerts'")).Should().Be("/music/concerts/");
        await host.InsertCategoryAsync("olx_uz_website", "concerts", "/olx-concerts/");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_categories WHERE external_key = 'concerts'")).Should().Be(2);
    }

    [Fact]
    public async Task Save_ShouldRejectASourceIdThatBelongsToAnotherKey()
    {
        await using var host = await CategoryHost.StartAsync();
        var mismatched = Staged(StageExternalType.Concerts) with { ContentSourceId = OlxId };

        var save = async () => await host.SaveAsync(db => db.Add(mismatched));

        var failure = (await save.Should().ThrowAsync<DbUpdateException>()).Which;
        failure.InnerException.Should().BeOfType<PostgresException>().Which.Should().Match<PostgresException>(error =>
            error.SqlState == PostgresErrorCodes.ForeignKeyViolation && error.ConstraintName == "fk_content_source_categories_content_source");
    }

    [Fact]
    public async Task Schema_ShouldHoldTheMemberAsTheRowsIdentity_AndNoInternalCategory()
    {
        await using var host = await CategoryHost.StartAsync();

        (await host.ColumnAsync("SELECT column_name FROM information_schema.columns WHERE table_schema = 'scfd' "
            + "AND table_name = 'content_source_categories' ORDER BY ordinal_position"))
            .Should().Equal("id", "content_source_key", "external_key", "route", "created_at", "updated_at", "content_source_id");
        (await host.ColumnAsync("SELECT indexname FROM pg_indexes WHERE schemaname = 'scfd' "
            + "AND tablename = 'content_source_categories' ORDER BY indexname"))
            .Should().Equal("pk_content_source_categories", "ux_content_source_categories_source_external", "ux_content_source_categories_source_route");
        (await host.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ux_content_source_categories_source_route'"))
            .Should().Contain("(content_source_key, route)");
        (await host.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ux_content_source_categories_source_external'"))
            .Should().Contain("(content_source_key, external_key)");
    }

    [Fact]
    public async Task Repository_ShouldFilterAllReadsAndRejectWritesOutsideTheComposedSources()
    {
        await using var host = await CategoryHost.StartAsync(composeStage: false);
        var olx = Olx(OlxExternalCategoryType.RealEstateApartmentsSale);
        await host.SaveAsync(db => db.Add(olx));
        await host.InsertCategoryAsync("stage_source", "concerts", "/concerts/");
        var otherId = await host.ScalarAsync<Guid>("SELECT id FROM scfd.content_source_categories WHERE content_source_key = 'stage_source'");

        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        (await repository.GetAllAsync()).Should().ContainSingle().Which.Id.Should().Be(olx.Id);
        (await repository.CountAsync()).Should().Be(1);
        (await repository.ExistsAsync(otherId)).Should().BeFalse();
        (await repository.GetByIdAsync(otherId)).Should().BeNull();
        (await repository.GetBySourceIdAsync(StageId)).Should().BeEmpty();
        var other = Staged(StageExternalType.Theatre);
        (await repository.UpsertRangeAsync([other])).Causes().Positions().Should().Equal((RangeWriteFailureType.Validation, 0));
        (await repository.UpsertRangeAsync([other with { Id = otherId }])).Causes().Positions()
            .Should().Equal((RangeWriteFailureType.Validation, 0));
        (await host.RowsAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task Model_ShouldHoldNoCategoryEntity_WhenTheHostComposesNoSource()
    {
        await using var host = await ModuleHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Model.FindEntityType(typeof(ContentSourceCategoryEntity)).Should().BeNull();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        (await repository.GetAllAsync()).Should().BeEmpty();
        (await repository.GetBySourceIdAsync(StageId)).Should().BeEmpty();
        (await repository.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
        (await repository.CountAsync()).Should().Be(0);
        (await repository.ExistsAsync(Guid.NewGuid())).Should().BeFalse();
        (await repository.UpsertRangeAsync([])).Items().Should().BeEmpty();
        var attempt = await repository.UpsertRangeAsync([Staged(StageExternalType.Concerts)]);
        attempt.Causes().Should().ContainSingle().Which.Error.Should().BeOfType<ValidationError>();
    }

    private static ContentSourceCategoryEntity<OlxExternalCategoryType> Olx(OlxExternalCategoryType external) =>
        new(SourceOf(OlxId, OlxKey), external);

    private static ContentSourceCategoryEntity<StageExternalType> Staged(StageExternalType external) =>
        new(SourceOf(StageId, StageKey), external);

    private static ContentSourceEntity SourceOf(Guid id, ContentSourceKey key) => new()
    {
        Id = id,
        Key = key,
        ContentPublisherId = Guid.Empty,
        ContentPublisherKey = default,
        Name = key.Value,
        PlatformInstanceType = PlatformInstanceType.Other,
        Url = new Uri("https://source.example/"),
        ReadMethod = ContentSourceReadMethod.Page,
        IsRegistered = true,
    };

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    public enum StageExternalType
    {
        [EnumRoute("/concerts/")]
        Concerts = 1,

        [EnumRoute("/theatre/")]
        Theatre,
    }

    /// <summary>The module over a fresh database, composed with OLX's categories and the test source's.</summary>
    private sealed class CategoryHost : IAsyncDisposable
    {
        private readonly string connectionString;

        private CategoryHost(ServiceProvider services, string connectionString, FakeTimeProvider clock)
        {
            Services = services;
            this.connectionString = connectionString;
            Clock = clock;
        }

        public ServiceProvider Services { get; }

        public FakeTimeProvider Clock { get; }

        public static async Task<CategoryHost> StartAsync(bool composeStage = true)
        {
            var connectionString = await ScfdTestDatabase.CreateMigratedAsync("categories");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero));
            var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
            services.AddScfd().Configure(options => options.ConnectionString = connectionString);
            services.AddFakeFiles();
            services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey);
            if (composeStage)
                services.AddScfdContentSourceCategories<StageExternalType>(StageKey);
            var provider = services.BuildServiceProvider(validateScopes: true);
            await provider.MigrateScfdOnStartupAsync("test");
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
            await db.Database.ExecuteSqlAsync($"""
                WITH publisher AS (
                    INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id)
                    VALUES(gen_random_uuid(),'fixture','Fixture','Test publisher',now(),now(),true,gen_random_uuid()) RETURNING id,key
                )
                INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,
                    platform_instance_type,url,read_method,is_registered,created_at,updated_at)
                SELECT s.id,s.key,s.key,p.id,p.key,'other','https://example.test/' || s.key,'page',s.key <> 'gone_source',now(),now()
                FROM publisher p CROSS JOIN (VALUES ({OlxId},{OlxKey.Value}), ({StageId},{StageKey.Value}),
                    (gen_random_uuid(),'gone_source')) AS s(id,key)
                """);

            return new CategoryHost(provider, connectionString, clock);
        }

        public async Task InsertCategoryAsync(string source, string external, string route)
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
            var inserted = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO scfd.content_source_categories(id,content_source_id,content_source_key,external_key,route,created_at,updated_at)
                SELECT gen_random_uuid(),id,key,{external},{route},now(),now() FROM scfd.content_sources WHERE key={source}
                """);
            inserted.Should().Be(1);
        }

        public async Task SaveAsync(Action<ScfdDbContext> change) => await SaveAsync(db =>
        {
            change(db);
            return Task.CompletedTask;
        });

        public async Task SaveAsync(Func<ScfdDbContext, Task> change)
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
            await change(db);
            await db.SaveChangesAsync();
        }

        public async Task<List<(string ContentSourceKey, string ExternalKey, string Route)>> RowsAsync()
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "SELECT content_source_key, external_key, route FROM scfd.content_source_categories ORDER BY content_source_key, external_key", connection);
            await using var reader = await command.ExecuteReaderAsync();
            List<(string, string, string)> rows = [];
            while (await reader.ReadAsync())
                rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));

            return rows;
        }

        public async Task<List<string>> ColumnAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();
            List<string> values = [];
            while (await reader.ReadAsync())
                values.Add(reader.GetString(0));

            return values;
        }

        public async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        public async ValueTask DisposeAsync()
        {
            await Services.DisposeAsync();
            PostgresServer.ClearPool(connectionString);
        }
    }
}
