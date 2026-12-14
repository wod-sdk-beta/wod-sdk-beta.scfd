using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source repository over the module's store: reads by key and publisher, validated writes.</summary>
public sealed class ContentSourceRepositoryTests
{
    [Fact]
    public Task CreateRangeAsync_ShouldRejectTheWholeBatchAndAllowRetryInTheSameScope() =>
        WithRowsAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion() =>
        WithRowsAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);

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
    public async Task Creates_ShouldRejectGraphsAndUnsupportedAddressesBeforeWritingEitherRow()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        var publishers = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var invalid = RepositoryRows.Publisher("attached") with { LogoFileId = Guid.Empty };
        var nested = RepositoryRows.Source(invalid, "nested") with { ContentPublisher = invalid };
        var result = await repository.CreateAsync(nested);
        result.Should().BeOfType<Result<ContentSourceEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await publishers.ExistsAsync(invalid.Id)).Should().BeFalse();
        (await repository.ExistsAsync(nested.Id)).Should().BeFalse();

        var publisher = await CreatePublisherAsync(host);
        var valid = RepositoryRows.Source(publisher, "valid");
        foreach (var url in new[] { "ftp://example.test/path", "https://user@example.test/path", "https://example.test/path#part" })
        {
            var bad = RepositoryRows.Source(publisher, "bad") with { Url = new Uri(url) };
            (await repository.CreateRangeAsync([valid, bad])).Should().BeOfType<Result.Failure>();
        }
        var unsupported = valid with { PlatformInstanceType = PlatformInstanceType.Instagram, ReadMethod = ContentSourceReadMethod.Page };
        (await repository.CreateAsync(unsupported)).Should().BeOfType<Result<ContentSourceEntity>.Failure>();
        (await repository.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UpdateAsync_ShouldPreserveTheSourceIdentityAndAllowDeregistration()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        ContentSourceEntity[] changes =
        [
            source with { Key = new("new_key") },
            source with { ContentPublisherId = other.ContentPublisherId, ContentPublisherKey = other.ContentPublisherKey },
            source with { PlatformInstanceType = PlatformInstanceType.Telegram },
            source with { Url = new Uri("https://example.test/another") },
            source with { Id = Guid.NewGuid() },
        ];
        foreach (var change in changes)
            (await repository.UpdateAsync(change)).Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();

        var accepted = source with { Name = "Changed", IsRegistered = false, ReadMethod = ContentSourceReadMethod.Feed, CreatedAt = default };
        (await repository.UpdateAsync(accepted)).IsSuccess.Should().BeTrue();
        var stored = (await repository.GetByKeyAsync(source.Key))!;
        stored.Id.Should().Be(source.Id);
        stored.ContentPublisherId.Should().Be(source.ContentPublisherId);
        stored.Url.Should().Be(source.Url);
        stored.CreatedAt.Should().Be(source.CreatedAt);
        stored.Name.Should().Be("Changed");
        stored.IsRegistered.Should().BeFalse();
        stored.ReadMethod.Should().Be(ContentSourceReadMethod.Feed);
    }

    [Fact]
    public async Task GetByPublisherIdAsync_ShouldOrderByCreationBeforeId()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await CreatePublisherAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        var first = RepositoryRows.Source(publisher, "early") with { Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff") };
        var second = RepositoryRows.Source(publisher, "late");
        (await repository.CreateAsync(first)).IsSuccess.Should().BeTrue();
        ((FakeTimeProvider)scope.ServiceProvider.GetRequiredService<TimeProvider>()).Advance(TimeSpan.FromHours(1));
        (await repository.CreateAsync(second)).IsSuccess.Should().BeTrue();
        (await repository.GetByPublisherIdAsync(publisher.Id)).Select(row => row.Id).Should().Equal(first.Id, second.Id);
    }

    [Fact]
    public async Task GetByKeyAsyncAndGetByPublisherIdAsync_ShouldReadTheCreatedSources()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await CreatePublisherAsync(host);
        var first = RepositoryRows.Source(publisher, "repository_first");
        var second = RepositoryRows.Source(publisher, "repository_second");

        var created = await host.RunAsync<IContentSourceRepository, Result>(sources => sources.CreateRangeAsync([first, second]));

        created.Should().BeOfType<Result.Success>();
        (await host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(sources => sources.GetByKeyAsync(second.Key)))!.Id.Should().Be(second.Id);
        (await host.RunAsync<IContentSourceRepository, IReadOnlyList<ContentSourceEntity>>(sources => sources.GetByPublisherIdAsync(publisher.Id)))
            .Select(source => source.Key).Should().BeEquivalentTo([first.Key, second.Key]);
    }

    [Fact]
    public async Task CreateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenTheSourceIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = RepositoryRows.Source(await CreatePublisherAsync(host), "repository_source") with { Url = new Uri("/relative", UriKind.Relative) };

        var result = await host.RunAsync<IContentSourceRepository, Result<ContentSourceEntity>>(sources => sources.CreateAsync(source));

        result.Should().BeOfType<Result<ContentSourceEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(sources => sources.GetByKeyAsync(source.Key))).Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenTheSourceIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);

        var result = await host.RunAsync<IContentSourceRepository, Result>(async sources =>
        {
            var stored = await sources.GetByKeyAsync(source.Key);
            stored!.Name = "";
            return await sources.UpdateAsync(stored);
        });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(sources => sources.GetByIdAsync(source.Id)))!.Name.Should().Be(source.Name);
    }

    private static async Task<ContentPublisherEntity> CreatePublisherAsync(RepositoryHost host)
    {
        var publisher = RepositoryRows.Publisher("repository_publisher");
        await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));
        return publisher;
    }
}
