using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Integration.Repositories;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>The content source repository over the module's store: reads and range upserts.</summary>
public sealed class ContentSourceRepositoryTests
{
    [Fact]
    public Task UpsertRangeAsync_ShouldRejectTheWholeBatchAndAllowRetryInTheSameScope()
    {
        return WithRowsAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);
    }

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion()
    {
        return WithRowsAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);
    }

    private static async Task WithRowsAsync(
        Func<IContentSourceRepository, ContentSourceEntity, ContentSourceEntity, Task> check)
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await CreatePublisherAsync(host);
        var valid = RepositoryRows.Source(publisher, "repository_first");
        var invalid = RepositoryRows.Source(publisher, "repository_second") with { Name = "" };
        await using var scope = host.Services.CreateAsyncScope();
        await check(scope.ServiceProvider.GetRequiredService<IContentSourceRepository>(), valid, invalid);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldWriteNeitherRow_WhenTheSourceCarriesAnUnstoredPublisherGraph()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        var publishers = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var invalid = RepositoryRows.Publisher("attached") with { LogoFileId = Guid.Empty };
        var nested = RepositoryRows.Source(invalid, "nested") with { ContentPublisher = invalid };

        var result = await repository.UpsertRangeAsync([nested]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 0));
        (await publishers.ExistsAsync(invalid.Id)).Should().BeFalse();
        (await repository.ExistsAsync(nested.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRejectUnsupportedAddressesBeforeWritingAnyRow()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        var publisher = await CreatePublisherAsync(host);
        var valid = RepositoryRows.Source(publisher, "valid");
        foreach (var url in new[] { "ftp://example.test/path", "https://user@example.test/path", "https://example.test/path#part" })
        {
            var bad = RepositoryRows.Source(publisher, "bad") with { Url = new Uri(url) };
            (await repository.UpsertRangeAsync([valid, bad])).Causes().Positions()
                .Should().Equal((RangeWriteFailureType.Validation, 1));
        }

        var unsupported = valid with { PlatformInstanceType = PlatformInstanceType.Instagram, ReadMethod = ContentSourceReadMethod.Page };
        (await repository.UpsertRangeAsync([unsupported])).Causes().Positions()
            .Should().Equal((RangeWriteFailureType.Validation, 0));
        (await repository.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldPreserveTheSourceIdentityAndAcceptItsMutableFields()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        var before = (await ReadAsync(host, source))!;
        ContentSourceEntity[] changes =
        [
            source with { Key = new("new_key") },
            source with { ContentPublisherId = other.ContentPublisherId, ContentPublisherKey = other.ContentPublisherKey },
            source with { PlatformInstanceType = PlatformInstanceType.Telegram },
            source with { Url = new Uri("https://example.test/another") },
        ];
        foreach (var change in changes)
        {
            var result = await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([change]);
            result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 0));
            result.Causes().Single().Error.Type.Should().Be(AppErrorType.Conflict);
        }

        (await ReadAsync(host, source)).Should().BeEquivalentTo(before, "a refused identity change writes nothing");
        (await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([source with { Id = Guid.NewGuid() }]))
            .Outcomes().Should().Equal((UpsertActionType.Unchanged, source.Id));

        var accepted = source with { Name = "Changed", ReadMethod = ContentSourceReadMethod.Feed, CreatedAt = default };
        (await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([accepted]))
            .Outcomes().Should().Equal((UpsertActionType.Updated, source.Id));
        var stored = (await ReadAsync(host, source))!;
        stored.Id.Should().Be(source.Id);
        stored.ContentPublisherId.Should().Be(source.ContentPublisherId);
        stored.Url.Should().Be(source.Url);
        stored.CreatedAt.Should().Be(before.CreatedAt);
        stored.Name.Should().Be("Changed");
        stored.ReadMethod.Should().Be(ContentSourceReadMethod.Feed);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldStoreEveryNewSourceUnderItsPublisher()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await CreatePublisherAsync(host);
        var first = RepositoryRows.Source(publisher, "repository_first");
        var second = RepositoryRows.Source(publisher, "repository_second");

        var written = await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([first, second]);

        written.Outcomes().Should().Equal((UpsertActionType.Inserted, first.Id), (UpsertActionType.Inserted, second.Id));
        (await host.RunAsync<IContentSourceRepository, IReadOnlyList<ContentSourceEntity>>(sources => sources.GetAllAsync()))
            .Select(source => (source.Key, source.Id, source.ContentPublisherId))
            .Should().BeEquivalentTo([(first.Key, first.Id, publisher.Id), (second.Key, second.Id, publisher.Id)]);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenTheSourceIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = RepositoryRows.Source(await CreatePublisherAsync(host), "repository_source") with { Url = new Uri("/relative", UriKind.Relative) };

        var result = await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([source]);

        result.Causes().Should().ContainSingle().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceRepository, int>(sources => sources.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReturnTheValidationErrorAndKeepTheStoredRow_WhenAStoredSourceBecomesInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);

        var result = await host.RunAsync<IContentSourceRepository, RangeResult>(async sources =>
        {
            var stored = await sources.GetByIdAsync(source.Id);
            return await sources.UpsertRangeAsync([stored! with { Name = "" }]);
        });

        result.Causes().Should().ContainSingle().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(sources => sources.GetByIdAsync(source.Id)))!.Name.Should().Be(source.Name);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldStoreTheLongestValues_AndRejectOneCharacterMore()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher(new string('p', OrganizationKey.MaxLength));
        (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher])).Outcomes().Should().ContainSingle();
        var origin = "https://example.test/";
        var longest = RepositoryRows.Source(publisher, new string('s', ContentSourceKey.MaxLength)) with
        {
            // Two bytes a letter, so a column that counted bytes would refuse the longest name.
            Name = new string('ы', ContentSourceConstants.MaxNameLength),
            Url = new Uri(origin + new string('a', ContentSourceConstants.MaxUrlLength - origin.Length)),
        };
        ContentSourceEntity[] longer =
        [
            longest with { Key = new(longest.Key.Value + "s") },
            longest with { Name = longest.Name + "ы" },
            longest with { Url = new Uri(longest.Url.AbsoluteUri + "a") },
        ];

        foreach (var row in longer)
            (await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([row])).Causes().Positions()
                .Should().Equal((RangeWriteFailureType.Validation, 0));
        (await host.UpsertAsync<IContentSourceRepository, ContentSourceEntity>([longest])).Outcomes()
            .Should().Equal((UpsertActionType.Inserted, longest.Id));

        var stored = await ReadAsync(host, longest);
        stored.Should().NotBeNull();
        stored!.Key.Should().Be(longest.Key);
        stored.Name.Should().Be(longest.Name);
        stored.Url.Should().Be(longest.Url);
    }

    private static Task<ContentSourceEntity?> ReadAsync(RepositoryHost host, ContentSourceEntity source)
    {
        return host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(
            sources => sources.GetByIdAsync(source.Id));
    }

    private static async Task<ContentPublisherEntity> CreatePublisherAsync(RepositoryHost host)
    {
        var publisher = RepositoryRows.Publisher("repository_publisher");
        (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher])).Outcomes().Should().ContainSingle();
        return publisher;
    }
}
