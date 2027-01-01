using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Postgres.Locks;

namespace Be.Data.Tests.Unit;

/// <summary>Checks the statements an advisory lock key renders.</summary>
public sealed class AdvisoryLockKeyTests
{
    [Fact]
    public void TransactionLockSql_ShouldHashTheNameOnTheServer()
    {
        var key = AdvisoryLockKey.Named("orders:numbering");

        key.TransactionLockSql.Should().Be("SELECT pg_advisory_xact_lock(hashtextextended('orders:numbering',0))");
        key.TryTransactionLockSql.Should().Be("SELECT pg_try_advisory_xact_lock(hashtextextended('orders:numbering',0))");
    }

    [Fact]
    public void TransactionLockSql_ShouldHoldTheClass_ForATwoPartKey()
    {
        AdvisoryLockKey.InClass(42, "host").TransactionLockSql.Should().Be("SELECT pg_advisory_xact_lock(42, hashtext('host'))");
        AdvisoryLockKey.InSpace("orders", "upgrade").TransactionLockSql
            .Should().Be("SELECT pg_advisory_xact_lock(hashtext('orders'), hashtext('upgrade'))");
    }

    [Fact]
    public void TransactionLockSql_ShouldQuoteAQuoteInTheName()
    {
        AdvisoryLockKey.Named("a'); DROP TABLE t; --").TransactionLockSql
            .Should().Be("SELECT pg_advisory_xact_lock(hashtextextended('a''); DROP TABLE t; --',0))");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Named_ShouldRefuseABlankName(string name)
    {
        FluentActions.Invoking(() => AdvisoryLockKey.Named(name)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Named_ShouldBeEqual_ForTheSameName()
    {
        AdvisoryLockKey.Named("posts").Should().Be(AdvisoryLockKey.Named("posts")).And.NotBe(AdvisoryLockKey.InClass(1, "posts"));
    }
}
