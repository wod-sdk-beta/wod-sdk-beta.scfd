using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Store;

namespace Scfd.Tests.Unit.Store;

/// <summary>The boot self-test's verdicts: the server version, UTF-8, <c>pg_trgm</c> on offer, Cyrillic trigrams.</summary>
public sealed class StoreSelfTestTests
{
    private const int Supported = 190000;

    [Fact]
    public void Evaluate_ShouldPass_WhenTheDatabaseIsUtf8WithTrigrams()
    {
        StoreSelfTest.Evaluate(new StoreProbe(Supported, "UTF8", IsTrigramAvailable: true, TrigramCount: 7)).Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldPassBeforeMigrating_WhenTheTrigramCountIsNotReadYet()
    {
        StoreSelfTest.Evaluate(new StoreProbe(Supported, "UTF8", IsTrigramAvailable: true, TrigramCount: null)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(160004, "16.4")]
    [InlineData(180001, "18.1")]
    public void Evaluate_ShouldRefuse_WhenTheServerIsOlderThanTheSupportedVersion(int serverVersion, string named)
    {
        var failures = StoreSelfTest.Evaluate(new StoreProbe(serverVersion, "UTF8", IsTrigramAvailable: true, TrigramCount: null));

        failures.Should().ContainSingle().Which.Should().StartWith($"the server is PostgreSQL {named}, older than 19");
    }

    [Fact]
    public void Evaluate_ShouldNameEachMissingPiece_WhenTheDatabaseFailsEveryCheck()
    {
        var failures = StoreSelfTest.Evaluate(new StoreProbe(Supported, "SQL_ASCII", IsTrigramAvailable: false, TrigramCount: 0));

        failures.Should().HaveCount(3);
        failures[0].Should().Contain("SQL_ASCII").And.Contain("UTF8");
        failures[1].Should().Contain("pg_trgm");
        failures[2].Should().Contain("show_trgm('привет')");
        StoreSelfTest.Describe(failures).Should().StartWith("SCFD refuses to start on this database: ");
    }
}
