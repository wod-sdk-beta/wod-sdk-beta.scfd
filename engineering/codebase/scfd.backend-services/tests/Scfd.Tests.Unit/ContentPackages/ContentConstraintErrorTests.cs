using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>Checks the error each content table gives a violated constraint, and what it leaves to propagate.</summary>
public sealed class ContentConstraintErrorTests
{
    // Written out, because the migrations name them: a renamed constant must fail here.
    private const string PublisherName = "ux_content_publishers_name";
    private const string SourceAddress = "ux_content_sources_address";
    private const string SourcePublisher = "fk_content_sources_content_publisher";
    private const string CategoryRoute = "ux_content_source_categories_source_route";
    private const string CategorySource = "fk_content_source_categories_content_source";

    [Fact]
    public void ToContentPublisherError_ShouldMapTheNameIndex()
    {
        Violation(PostgresErrorCodes.UniqueViolation, PublisherName).ToContentPublisherError()
            .Should().Be(ContentPublisherErrors.RangeNameTaken());
    }

    [Fact]
    public void ToContentSourceError_ShouldMapTheAddressAndThePublisher()
    {
        Violation(PostgresErrorCodes.UniqueViolation, SourceAddress).ToContentSourceError()
            .Should().Be(ContentSourceSyncErrors.RangeAddressTaken());
        Violation(PostgresErrorCodes.ForeignKeyViolation, SourcePublisher).ToContentSourceError()
            .Should().Be(ContentSourceSyncErrors.RangePublisherNotStored());
    }

    [Fact]
    public void ToContentSourceCategoryError_ShouldMapTheRouteAndTheSource()
    {
        Violation(PostgresErrorCodes.UniqueViolation, CategoryRoute).ToContentSourceCategoryError()
            .Should().Be(ContentSourceCategoryErrors.RangeRouteTaken());
        Violation(PostgresErrorCodes.ForeignKeyViolation, CategorySource).ToContentSourceCategoryError()
            .Should().Be(ContentSourceCategoryErrors.RangeSourceNotStored());
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation, "pk_content_publishers")]
    [InlineData(PostgresErrorCodes.UniqueViolation, null)]
    [InlineData(PostgresErrorCodes.ProgramLimitExceeded, PublisherName)]
    public void ToContentPublisherError_ShouldReturnNull_WhenTheConstraintOrTheStateIsAnother(
        string state,
        string? constraint)
    {
        Violation(state, constraint).ToContentPublisherError().Should().BeNull();
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation, "pk_content_sources")]
    [InlineData(PostgresErrorCodes.ProgramLimitExceeded, SourceAddress)]
    [InlineData(PostgresErrorCodes.UniqueViolation, SourcePublisher)]
    public void ToContentSourceError_ShouldReturnNull_WhenTheConstraintOrTheStateIsAnother(
        string state,
        string constraint)
    {
        Violation(state, constraint).ToContentSourceError().Should().BeNull();
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation, "ux_content_source_categories_source_external")]
    [InlineData(PostgresErrorCodes.ProgramLimitExceeded, CategoryRoute)]
    [InlineData(PostgresErrorCodes.UniqueViolation, CategorySource)]
    public void ToContentSourceCategoryError_ShouldReturnNull_WhenTheConstraintOrTheStateIsAnother(
        string state,
        string constraint)
    {
        Violation(state, constraint).ToContentSourceCategoryError().Should().BeNull();
    }

    private static PostgresException Violation(string state, string? constraint)
    {
        return new("refused", "ERROR", "ERROR", state, constraintName: constraint);
    }
}
