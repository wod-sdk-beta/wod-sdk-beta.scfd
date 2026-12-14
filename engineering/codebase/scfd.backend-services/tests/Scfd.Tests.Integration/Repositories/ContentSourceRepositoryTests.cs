using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source repository over the module's store: reads by key and publisher, validated writes.</summary>
public sealed class ContentSourceRepositoryTests
{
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
    public async Task CreateRangeAsync_ShouldWriteNothing_WhenOneSourceIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await CreatePublisherAsync(host);
        var valid = RepositoryRows.Source(publisher, "repository_first");
        var invalid = RepositoryRows.Source(publisher, "repository_second") with { Name = "" };

        var result = await host.RunAsync<IContentSourceRepository, Result>(sources => sources.CreateRangeAsync([valid, invalid]));

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceRepository, IReadOnlyList<ContentSourceEntity>>(sources => sources.GetByPublisherIdAsync(publisher.Id))).Should().BeEmpty();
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
