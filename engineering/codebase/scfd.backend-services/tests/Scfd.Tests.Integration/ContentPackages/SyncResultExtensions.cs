using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Reads the failure of a sync result in a test.</summary>
internal static class SyncResultExtensions
{
    /// <summary>Asserts the sync failed and returns its one failure.</summary>
    /// <param name="result">The sync's result.</param>
    internal static ContentPackageSyncError ShouldFail(this Result<ContentPackageSyncSummary> result)
    {
        return result.Should().BeOfType<Result<ContentPackageSyncSummary>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
    }
}
