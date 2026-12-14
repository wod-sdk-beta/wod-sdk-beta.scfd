using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content publisher repository over the module's store: reads by key, validated writes.</summary>
public sealed class ContentPublisherRepositoryTests
{
    [Fact]
    public async Task GetByKeyAsync_ShouldReadTheCreatedPublisher()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher");

        var created = await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));
        var read = await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(publisher.Key));

        created.Should().BeOfType<Result<ContentPublisherEntity>.Success>();
        read.Should().NotBeNull();
        read!.Id.Should().Be(publisher.Id);
        read.Name.Should().Be(publisher.Name);
    }

    [Fact]
    public async Task CreateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenThePublisherIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher") with { Name = "" };

        var result = await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));

        result.Should().BeOfType<Result<ContentPublisherEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(publisher.Key))).Should().BeNull();
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldWriteNothing_WhenOnePublisherIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var valid = RepositoryRows.Publisher("repository_publisher");
        var invalid = RepositoryRows.Publisher("repository_other") with { LogoFileId = Guid.Empty };

        var result = await host.RunAsync<IContentPublisherRepository, Result>(publishers => publishers.CreateRangeAsync([valid, invalid]));

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(valid.Key))).Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenThePublisherIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher");
        await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));

        var result = await host.RunAsync<IContentPublisherRepository, Result>(async publishers =>
        {
            var stored = await publishers.GetByIdAsync(publisher.Id);
            stored!.Name = "";
            return await publishers.UpdateAsync(stored);
        });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByIdAsync(publisher.Id)))!
            .Name.Should().Be(publisher.Name);
    }
}
