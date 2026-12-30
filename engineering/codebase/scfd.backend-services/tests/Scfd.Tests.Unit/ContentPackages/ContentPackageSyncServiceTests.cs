using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>Checks what the package sync does before it opens its transaction.</summary>
public sealed class ContentPackageSyncServiceTests
{
    private static readonly ContentPackageDeclaration Market = SyncSamples.Package(
        [SyncSamples.Publisher("market")], [SyncSamples.Source("market_website", "market")],
        [ContentSourceCategoryBinding.Of<SyncCategoryType>(new ContentSourceKey("market_website"), "market_categories")]);

    [Theory]
    [InlineData(nameof(ContentPackageDeclaration.ContentPublishers))]
    [InlineData(nameof(ContentPackageDeclaration.ContentSources))]
    [InlineData(nameof(ContentPackageDeclaration.CategoryBindings))]
    public async Task SyncAsync_ShouldFailAtTheCompositionStageBeforeAnyUpload_WhenAPackageHoldsANullEntry(string collection)
    {
        var package = collection switch
        {
            nameof(ContentPackageDeclaration.ContentPublishers) => Market with { ContentPublishers = [.. Market.ContentPublishers, null!] },
            nameof(ContentPackageDeclaration.ContentSources) => Market with { ContentSources = [.. Market.ContentSources, null!] },
            _ => Market with { CategoryBindings = [.. Market.CategoryBindings, null!] },
        };
        var publishers = new CountingPublisherSync();
        // No store and no later vector: a composition failure reaches neither.
        var sync = new ContentPackageSyncService([package], [], publishers, null!, null!, null!, new SourceReaders([]), [], null!, [], new EligibleContentSources(),
            SystemUtcClock.Instance, NullLogger<ContentPackageSyncService>.Instance);

        var result = await sync.SyncAsync();

        var error = result.Should().BeOfType<Result<ContentPackageSyncSummary>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Composition);
        error.Type.Should().Be(AppErrorType.Validation);
        publishers.Uploads.Should().Be(0);
    }

    [Fact]
    public async Task SyncAsync_ShouldNameTheSourceAndTheRuleBeforeAnyUpload_WhenAReaderIsBoundToAnUndeclaredSource()
    {
        var publishers = new CountingPublisherSync();
        var readers = new SourceReaders([new(new GenericSourceAdapter(ContentSourceReadMethod.Page), new ContentSourceKey("market_websit"))]);
        var sync = new ContentPackageSyncService([Market], [], publishers, null!, null!, null!, readers, [], null!, [], new EligibleContentSources(),
            SystemUtcClock.Instance, NullLogger<ContentPackageSyncService>.Instance);

        var error = (ContentPackageSyncError)((Result<ContentPackageSyncSummary>.Failure)await sync.SyncAsync()).Error;

        (error.StageType, error.ContentSourceKey?.Value).Should().Be((ContentPackageSyncStageType.Composition, "market_websit"));
        ((ValidationError)error.Cause!).Failures.Should().ContainSingle().Which.Code.Should().Be("ForeignReader");
        publishers.Uploads.Should().Be(0);
    }

    /// <summary>Counts the logo uploads and stops a sync that gets that far.</summary>
    private sealed class CountingPublisherSync : IContentPublisherSyncService
    {
        public int Uploads { get; private set; }

        public Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(
            IReadOnlyList<ContentPublisherSpec> specs,
            CancellationToken cancellationToken = default)
        {
            Uploads++;

            return Task.FromResult(Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Fail(
                AppErrorFactory.Conflict("The upload was reached.")));
        }

        public Task<Result<ContentPublisherSyncOutcome>> SyncAsync(
            IReadOnlyList<ContentPublisherSpec> specs,
            IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result> SyncTextsAsync(
            IReadOnlyList<ContentPackageDeclaration> packages,
            IReadOnlyDictionary<OrganizationKey, Guid> storedIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
