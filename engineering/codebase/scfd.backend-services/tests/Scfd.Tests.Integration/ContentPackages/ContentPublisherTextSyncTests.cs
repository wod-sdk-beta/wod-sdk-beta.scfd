using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The publishers' texts on Postgres: the store holds what a package declares in other languages.</summary>
public sealed class ContentPublisherTextSyncTests
{
    private const string Texts = "SELECT coalesce(string_agg(concat_ws(':', p.key, t.language, t.description), '|' ORDER BY p.key, t.language), '')"
        + " FROM scfd.content_publisher_texts t JOIN scfd.content_publishers p ON p.id = t.content_publisher_id";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldFollowTheDeclaration_WhenATextIsAddedChangedAndDropped()
    {
        await using var database = await SyncHost.CreateDatabaseAsync();

        (await SyncedAsync(database, Market(("ru", "Рынок."), ("uz", "Bozor.")))).Should().Be("market:ru:Рынок.|market:uz:Bozor.");
        string written = await ContentStoreProbe.ScalarAsync<string>(database, "SELECT string_agg(xmin::text, ',' ORDER BY language) FROM scfd.content_publisher_texts");

        (await SyncedAsync(database, Market(("ru", "Рынок."), ("uz", "Bozor.")))).Should().Be("market:ru:Рынок.|market:uz:Bozor.");
        (await ContentStoreProbe.ScalarAsync<string>(database, "SELECT string_agg(xmin::text, ',' ORDER BY language) FROM scfd.content_publisher_texts"))
            .Should().Be(written, "a restart with the same package writes no row");

        (await SyncedAsync(database, Market(("ru", "Ярмарка."), ("uz-Cyrl", "Бозор.")))).Should().Be("market:ru:Ярмарка.|market:uz-Cyrl:Бозор.");
        (await SyncedAsync(database, Market())).Should().BeEmpty("a package of one language leaves no other");
    }

    [Fact]
    public async Task Sync_ShouldKeepTheTextsOfAPublisher_WhenItsPackageIsNotLoaded()
    {
        await using var database = await SyncHost.CreateDatabaseAsync();
        await SyncedAsync(database, Market(("ru", "Рынок.")));

        (await SyncedAsync(database, PackageSamples.Package([PackageSamples.Publisher("fair", "Fair")], []))).Should().Be("market:ru:Рынок.");
    }

    [Fact]
    public async Task Sync_ShouldStoreNothing_WhenATranslationIsTooLong()
    {
        await using var database = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(database, Market(("ru", new string('я', 1001))));

        var error = (await host.SyncAsync()).Should().BeOfType<Result<ContentPackageSyncSummary>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;

        (error.StageType, error.ContentPublisherKey?.Value).Should().Be((ContentPackageSyncStageType.Publishers, "market"));
        (await ContentStoreProbe.ScalarAsync<long>(database, "SELECT count(*) FROM scfd.content_publishers")).Should().Be(0);
    }

    private async Task<string> SyncedAsync(string database, ContentPackageDeclaration package)
    {
        await using var host = await StartAsync(database, package);
        await host.SyncedAsync();

        return await ContentStoreProbe.ScalarAsync<string>(database, Texts);
    }

    private Task<SyncHost> StartAsync(string database, ContentPackageDeclaration package) =>
        SyncHost.StartAsync(database, olx: false, afisha: false, _clock, configure: services => services.AddSingleton(package));

    private static ContentPackageDeclaration Market(params (string Language, string Text)[] translations)
    {
        var publisher = PackageSamples.Publisher("market", "Market");

        return PackageSamples.Package([publisher], []) with
        {
            Brands =
            [
                new BrandSpec
                {
                    Key = "market",
                    OrganizationKey = publisher.Key,
                    Name = publisher.Name,
                    Description = new LocalizedText(publisher.Description, translations.ToDictionary(text => text.Language, text => text.Text)),
                    Logo = publisher.Logo,
                },
            ],
        };
    }
}
