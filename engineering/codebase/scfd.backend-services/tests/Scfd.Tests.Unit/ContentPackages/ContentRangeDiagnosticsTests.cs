using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Unit.ContentPackages;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Checks the diagnostics each content repository gives a range it rejects before any SQL.</summary>
public sealed class ContentRangeDiagnosticsTests
{
    private static readonly ContentSourceKey North = new("north");

    [Fact]
    public async Task UpsertRangeAsync_ShouldReportEveryRepeatedPublisherUnderKeyAndId_AndNeverABlankKey()
    {
        var first = Publisher("north");
        ContentPublisherEntity[] range =
        [
            first, Publisher("north"), null!, Publisher(" "), Publisher(" "), Publisher("south") with { Id = first.Id },
        ];

        var fields = await RejectAsync<IContentPublisherRepository>(repository => repository.UpsertRangeAsync(range));

        fields.Select(row => row.Index).Should().Equal(0, 1, 2, 3, 4, 5);
        fields[0].Fields.Should().Equal("DuplicateId:Id", "DuplicateKey:Key");
        fields[1].Fields.Should().Equal("DuplicateKey:Key");
        fields[2].Fields.Should().Equal("MissingItem:");
        fields[3].Fields.Should().NotBeEmpty().And.NotContain("DuplicateKey:Key");
        fields[4].Fields.Should().NotBeEmpty().And.NotContain("DuplicateKey:Key");
        fields[5].Fields.Should().Equal("DuplicateId:Id");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReportEveryRepeatedSourceUnderKey_AndNeverABlankKey()
    {
        ContentSourceEntity[] range = [Source("north"), Source(" "), Source("north"), Source(" ")];

        var fields = await RejectAsync<IContentSourceRepository>(repository => repository.UpsertRangeAsync(range));

        fields.Select(row => row.Index).Should().Equal(0, 1, 2, 3);
        fields[0].Fields.Should().Equal("DuplicateKey:Key");
        fields[1].Fields.Should().NotBeEmpty().And.NotContain("DuplicateKey:Key");
        fields[2].Fields.Should().Equal("DuplicateKey:Key");
        fields[3].Fields.Should().NotBeEmpty().And.NotContain("DuplicateKey:Key");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReportRepeatedAndUnmappedCategories_AndNeverGroupABlankSourceKey()
    {
        ContentSourceCategoryEntity[] range =
        [
            Category("north"), Category("north"), Category("south"), Category("south"), Category(" "), Category(" "),
        ];

        var fields = await RejectAsync<IContentSourceCategoryRepository>(repository => repository.UpsertRangeAsync(range));

        fields.Select(row => row.Index).Should().Equal(0, 1, 2, 3, 4, 5);
        fields[0].Fields.Should().Equal("DuplicateKey:Key");
        fields[1].Fields.Should().Equal("DuplicateKey:Key");
        fields[2].Fields.Should().Equal("UnmappedCategory:ContentSourceKey", "DuplicateKey:Key");
        fields[3].Fields.Should().Equal("UnmappedCategory:ContentSourceKey", "DuplicateKey:Key");
        fields[4].Fields.Should().Contain("UnmappedCategory:ContentSourceKey").And.NotContain("DuplicateKey:Key");
        fields[5].Fields.Should().Contain("UnmappedCategory:ContentSourceKey").And.NotContain("DuplicateKey:Key");
    }

    /// <summary>Upserts through the module's repository over no database: a rejected atomic range never connects.</summary>
    private static async Task<IReadOnlyList<(int Index, string[] Fields)>> RejectAsync<TRepository>(
        Func<TRepository, Task<RangeResult>> upsert) where TRepository : notnull
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = "Host=127.0.0.1;Port=1;Database=unused;Timeout=1");
        services.AddScfdContentSourceCategories<SyncCategoryType>(North);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var result = await upsert(scope.ServiceProvider.GetRequiredService<TRepository>());

        return [.. result.Should().BeOfType<RangeResult.Failure>().Subject.Error
            .Cast<IndexedRangeWriteFailureModel>()
            .Select(failure => (failure.InputIndex, ((ValidationError)failure.Error).Failures
                .Select(field => $"{field.Code}:{field.Property}").ToArray()))];
    }

    private static ContentPublisherEntity Publisher(string key)
    {
        return new()
        {
            Id = Guid.CreateVersion7(), Key = new OrganizationKey(key), Name = "Market", Description = "A market.",
            LogoFileId = Guid.CreateVersion7(),
        };
    }

    private static ContentSourceEntity Source(string key)
    {
        var spec = SyncSamples.Source(key, "market");

        return new ContentSourceEntity
        {
            Id = Guid.CreateVersion7(), Key = spec.Key, ContentPublisherId = Guid.CreateVersion7(),
            ContentPublisherKey = spec.ContentPublisherKey, Name = spec.Name, PlatformInstanceType = spec.PlatformInstanceType,
            Url = spec.Url, ReadMethod = spec.ReadMethod,
        };
    }

    private static ContentSourceCategoryEntity Category(string sourceKey)
    {
        return new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), Source(sourceKey), SyncCategoryType.Fruit);
    }
}
