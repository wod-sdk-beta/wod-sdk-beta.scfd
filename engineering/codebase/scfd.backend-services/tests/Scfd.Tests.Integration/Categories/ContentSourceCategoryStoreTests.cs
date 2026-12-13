using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace Scfd.Tests.Integration.Categories;

/// <summary>Two sources' categories in the one table: each closed type reads its own rows.</summary>
public sealed class ContentSourceCategoryStoreTests
{
    private static readonly ContentSourceKey OlxKey = new(OlxConstants.SourceKey);
    private static readonly ContentSourceKey StageKey = new("stage_source");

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
        await host.ScalarAsync<object?>(
            "INSERT INTO scfd.content_source_categories (id, content_source_key, external_key, route, created_at, updated_at) "
            + "VALUES (gen_random_uuid(), 'olx_uz_website', 'removed_member', '/removed/', now(), now())");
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
        await host.ScalarAsync<object?>(
            "INSERT INTO scfd.content_source_categories (id, content_source_key, external_key, route, created_at, updated_at) "
            + "VALUES (gen_random_uuid(), 'gone_source', 'whatever', '/gone/', now(), now())");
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
        await host.ScalarAsync<object?>(
            "INSERT INTO scfd.content_source_categories (id, content_source_key, external_key, route, created_at, updated_at) "
            + "VALUES (gen_random_uuid(), 'olx_uz_website', 'whatever', '/concerts/', now(), now())");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_categories WHERE route = '/concerts/'")).Should().Be(2);
    }

    [Fact]
    public async Task TypedQuery_ShouldReadAndCleanOnlyItsOwnSource_WhenOneSourceIsComposed()
    {
        await using var host = await CategoryHost.StartAsync(composeStage: false);
        await host.SaveAsync(db => db.Add(Olx(OlxExternalCategoryType.RealEstateApartmentsSale)));
        await host.ScalarAsync<object?>(
            "INSERT INTO scfd.content_source_categories (id, content_source_key, external_key, route, created_at, updated_at) "
            + "VALUES (gen_random_uuid(), 'stage_source', 'concerts', '/concerts/', now(), now())");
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
        await host.ScalarAsync<object?>(
            "INSERT INTO scfd.content_source_categories (id, content_source_key, external_key, route, created_at, updated_at) "
            + "VALUES (gen_random_uuid(), 'olx_uz_website', 'concerts', '/olx-concerts/', now(), now())");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_categories WHERE external_key = 'concerts'")).Should().Be(2);
    }

    [Fact]
    public async Task Schema_ShouldHoldTheMemberAsTheRowsIdentity_AndNoInternalCategory()
    {
        await using var host = await CategoryHost.StartAsync();

        (await host.ColumnAsync("SELECT column_name FROM information_schema.columns WHERE table_schema = 'scfd' "
            + "AND table_name = 'content_source_categories' ORDER BY ordinal_position"))
            .Should().Equal("id", "content_source_key", "external_key", "route", "created_at", "updated_at");
        (await host.ColumnAsync("SELECT indexname FROM pg_indexes WHERE schemaname = 'scfd' "
            + "AND tablename = 'content_source_categories' ORDER BY indexname"))
            .Should().Equal("pk_content_source_categories", "ux_content_source_categories_source_external", "ux_content_source_categories_source_route");
        (await host.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ux_content_source_categories_source_route'"))
            .Should().Contain("(content_source_key, route)");
        (await host.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ux_content_source_categories_source_external'"))
            .Should().Contain("(content_source_key, external_key)");
    }

    [Fact]
    public async Task Model_ShouldHoldNoCategoryEntity_WhenTheHostComposesNoSource()
    {
        await using var host = await ModuleHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Model.FindEntityType(typeof(ContentSourceCategoryEntity)).Should().BeNull();
    }

    private static ContentSourceCategoryEntity<OlxExternalCategoryType> Olx(OlxExternalCategoryType external) => new(OlxKey, external);

    private static ContentSourceCategoryEntity<StageExternalType> Staged(StageExternalType external) => new(StageKey, external);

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
            var connectionString = (await PostgresServer.SharedAsync()).NewDatabase("categories");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero));
            var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
            services.AddScfd().Configure(options => options.ConnectionString = connectionString);
            services.AddFakeFiles();
            services.AddScfdContentSourceCategories<OlxExternalCategoryType>(OlxKey);
            if (composeStage)
                services.AddScfdContentSourceCategories<StageExternalType>(StageKey);
            var provider = services.BuildServiceProvider(validateScopes: true);
            await provider.MigrateScfdOnStartupAsync("test");

            return new CategoryHost(provider, connectionString, clock);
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
            NpgsqlConnection.ClearAllPools();
        }
    }
}
