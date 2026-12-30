using System.Collections;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Validators;

namespace Scfd.Tests.Unit.ContentPackages;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Checks the input positions and field errors retained by content range validation.</summary>
public sealed class ContentRangeValidationTests
{
    private static readonly UpsertRangeOptions PerItem =
        new() { ValidationProcessingMethod = RangeProcessingMethod.PerItem };
    private static readonly FluentValidationAdapter<ContentPublisherEntity> Publishers =
        new([new ContentPublisherValidator()]);
    private static readonly FluentValidationAdapter<ContentSourceEntity> Sources = new([new ContentSourceValidator()]);
    private static readonly FluentValidationAdapter<ContentSourceCategoryEntity> Categories =
        new([new ContentSourceCategoryValidator()]);
    private static readonly Func<ContentSourceCategoryEntity, FieldError?> NoRowError = static _ => null;

    [Fact]
    public void Validate_ShouldKeepEveryIndex_WhenTheRangeIsValid()
    {
        var result = Validate([Publisher("north"), Publisher("south")], Publishers);

        result.ValidIndices.Should().Equal(0, 1);
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldAcceptAnEmptyRange()
    {
        var result = Validate([], Publishers);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRejectTextTheStoreCannotHold_AndKeepAPairedSurrogate()
    {
        // Built here: an attribute's arguments cannot carry half a surrogate pair.
        foreach (var text in new[] { "a\0b", "a\ud800", "\udc00a", "\ud800a\udc00" })
        {
            var publisher = Publisher("north") with { Name = text, Description = text };
            var source = Source("north") with { Name = text };

            Fields(Validate([publisher], Publishers).Failures.Single()).Select(field => field.Property).Should().Equal("Name", "Description");
            Fields(Validate([source], Sources).Failures.Single()).Select(field => field.Property).Should().Equal("Name");
        }

        var paired = Publisher("north") with { Name = "Fair \ud83d\ude00", Description = "\ud83d\ude00" };

        Validate([paired], Publishers).Failures.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", "NotEmptyValidator")]
    [InlineData("   ", "NotEmptyValidator")]
    [InlineData("Invalid-key", "RegularExpressionValidator")]
    public void Validate_ShouldKeepTheKeyRuleFailureForEachEntity(string key, string code)
    {
        var publisher = Publisher("valid") with { Key = new OrganizationKey(key) };
        var source = Source("valid") with { Key = new ContentSourceKey(key) };
        var category = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), source, SyncCategoryType.Fruit);

        var publisherFailure = Validate([publisher], Publishers).Failures.Single();
        var sourceFailure = Validate([source], Sources).Failures.Single();
        var categoryFailure = Validate([category], Categories, NoRowError).Failures.Single();

        foreach (var failure in new[] { publisherFailure, sourceFailure, categoryFailure })
            Fields(failure).Should().ContainSingle().Which.Code.Should().Be(code);
    }

    [Fact]
    public void Validate_ShouldApplyTheDeclaredKeyLimitBeforeThePattern()
    {
        var key = new string('a', OrganizationKey.MaxLength);
        var valid = Publisher("first") with { Key = new OrganizationKey(key) };
        var invalid = Publisher("second") with { Key = new OrganizationKey(key + "!") };

        var result = Validate([valid, invalid], Publishers, PerItem);

        result.ValidIndices.Should().Equal(0);
        Fields(result.Failures.Single()).Should().ContainSingle().Which.Code.Should().Be("MaximumLengthValidator");
    }

    [Fact]
    public void Validate_ShouldRejectTheWholeRangeByDefault_AndKeepAllFieldErrorsAndNullItems()
    {
        var invalid = Publisher("broken") with { Name = "", Description = "", LogoFileId = Guid.Empty };

        var result = Validate(
            [Publisher("north"), null!, invalid, Publisher("south")], Publishers);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(1, 2);
        Fields(result.Failures[0]).Should().ContainSingle().Which.Code.Should().Be("MissingItem");
        Fields(result.Failures[1]).Select(field => field.Property).Should()
            .BeEquivalentTo(["Name", "Description", "LogoFileId"]);
    }

    [Fact]
    public void Validate_ShouldRejectEveryDuplicateIncludingTheFirst_WhenAnInvalidPublisherRepeatsBothIdAndKey()
    {
        var first = Publisher("north");
        var second = Publisher("south");
        var invalid = first with { Id = second.Id, Name = "" };

        var result = Validate(
            [first, Publisher("east"), second, null!, invalid, Publisher("west"), Publisher("north")],
            Publishers, PerItem);

        result.ValidIndices.Should().Equal(1, 5);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 2, 3, 4, 6);
        Fields(result.Failures[0]).Should().ContainSingle().Which.Code.Should().Be("DuplicateKey");
        Fields(result.Failures[1]).Should().ContainSingle().Which.Code.Should().Be("DuplicateId");
        Fields(result.Failures[2]).Should().ContainSingle().Which.Code.Should().Be("MissingItem");
        Fields(result.Failures[3]).Select(field => field.Property).Should().BeEquivalentTo(["Name", "Id", "Key"]);
        Fields(result.Failures[4]).Should().ContainSingle().Which.Code.Should().Be("DuplicateKey");
    }

    [Fact]
    public void Validate_ShouldReportMissingIdsOnlyOnce_WhenEveryRowHasAnEmptyId()
    {
        var first = Publisher("north") with { Id = Guid.Empty };
        var second = Publisher("south") with { Id = Guid.Empty };

        var result = Validate([first, second], Publishers, PerItem);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 1);
        foreach (var failure in result.Failures)
            Fields(failure).Should().ContainSingle().Which.Property.Should().Be("Id");
    }

    [Fact]
    public void Validate_ShouldRejectSourcesByKey_EvenWhenThePublisherAndUrlDiffer()
    {
        var first = Source("north");
        var other = Source("north") with
        {
            Url = new Uri("https://other.example/"), ContentPublisherKey = new OrganizationKey("other"),
        };

        var result = Validate([first, Source("south"), other], Sources, PerItem);

        result.ValidIndices.Should().Equal(1);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 2);
        foreach (var failure in result.Failures)
            Fields(failure).Should().ContainSingle().Which.Property.Should().Be("Key");
    }

    [Fact]
    public void Validate_ShouldGroupCategoriesBySourceKeyAndExternalMember_EvenWhenTheSourceIdsDiffer()
    {
        var source = Source("north");
        var first = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), source, SyncCategoryType.Fruit);
        var otherMember = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), source, SyncCategoryType.Stalls);
        var otherSource = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), Source("south"), SyncCategoryType.Fruit);
        var duplicate = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), Source("north"), SyncCategoryType.Fruit)
        {
            Route = "/new/",
        };

        var result = Validate(
            [first, otherMember, otherSource, duplicate], Categories, NoRowError, PerItem);

        result.ValidIndices.Should().Equal(1, 2);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 3);
        foreach (var failure in result.Failures)
            Fields(failure).Should().ContainSingle().Which.Property.Should().Be("ExternalKey");
    }

    [Fact]
    public void Validate_ShouldAcceptTheSameSnakeCaseExternalKey_WhenTheSourceKeysDiffer()
    {
        var north = new ContentSourceCategoryEntity<NorthCategoryType>(Guid.CreateVersion7(), Source("north"), NorthCategoryType.FreshFruit);
        var south = new ContentSourceCategoryEntity<SouthCategoryType>(Guid.CreateVersion7(), Source("south"), SouthCategoryType.FreshFruit);

        var result = Validate([north, south], Categories, NoRowError);

        north.ExternalKey.Should().Be("fresh_fruit");
        south.ExternalKey.Should().Be("fresh_fruit");
        result.ValidIndices.Should().Equal(0, 1);
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldLeaveNoEligibleRows_WhenEveryItemFailsPerItemValidation()
    {
        var result = Validate(
            [Publisher("north") with { Name = "" }, null!, Publisher("south") with { LogoFileId = Guid.Empty }],
            Publishers, PerItem);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(issue => issue.InputIndex).Should().Equal(0, 1, 2);
        result.Failures.Should().OnlyContain(issue => issue.Type == RangeWriteFailureType.Validation);
        Fields(result.Failures[0]).Should().ContainSingle().Which.Property.Should().Be("Name");
        Fields(result.Failures[1]).Should().ContainSingle().Which.Code.Should().Be("MissingItem");
        Fields(result.Failures[2]).Should().ContainSingle().Which.Property.Should().Be("LogoFileId");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRejectIndependentWrites_BeforeInspectingEvenAnEmptyRange()
    {
        var options = PerItem with { WriteProcessingMethod = RangeProcessingMethod.PerItem };

        await Assert.ThrowsAsync<NotSupportedException>(() => Repository().UpsertRangeAsync(new UnreadableList(), options));
        await Assert.ThrowsAsync<NotSupportedException>(() => Repository().UpsertRangeAsync([], options));
    }

    [Theory]
    [InlineData((RangeProcessingMethod)42, RangeProcessingMethod.Atomic)]
    [InlineData(RangeProcessingMethod.Atomic, (RangeProcessingMethod)42)]
    public async Task UpsertRangeAsync_ShouldRejectAnUnknownMethod_BeforeInspectingTheInput(
        RangeProcessingMethod validation,
        RangeProcessingMethod write)
    {
        var options = new UpsertRangeOptions { ValidationProcessingMethod = validation, WriteProcessingMethod = write };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Repository().UpsertRangeAsync(new UnreadableList(), options));
    }

    [Fact]
    public void Validate_ShouldHonorCancellation_BeforeInspectingTheInput()
    {
        var token = new CancellationToken(canceled: true);

        Assert.Throws<OperationCanceledException>(() =>
            Validate(new UnreadableList(), Publishers, cancellationToken: token));
    }

    [Fact]
    public void Validate_ShouldRejectAnUnmappedCategoryAtItsPosition_WithOneUnmappedCategoryField()
    {
        var row = Category(Source("north"), SyncCategoryType.Fruit);

        var result = Validate([row], Categories, Except(row));

        result.ValidIndices.Should().BeEmpty();
        var failure = result.Failures.Should().ContainSingle().Which;
        failure.InputIndex.Should().Be(0);
        var field = Fields(failure).Should().ContainSingle().Which;
        field.Code.Should().Be("UnmappedCategory");
        field.Property.Should().Be("ContentSourceKey");
    }

    [Fact]
    public void Validate_ShouldKeepTheMappedRowsBesideAnUnmappedOne_WhenValidationIsPerItem()
    {
        var source = Source("north");
        var first = Category(source, SyncCategoryType.Fruit);
        var unmapped = Category(source, SyncCategoryType.Stalls);
        var last = Category(Source("south"), SyncCategoryType.Fruit);

        var result = Validate([first, unmapped, last], Categories, Except(unmapped), PerItem);

        result.ValidIndices.Should().Equal(0, 2);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(1);
        Fields(result.Failures[0]).Should().ContainSingle().Which.Code.Should().Be("UnmappedCategory");
    }

    [Fact]
    public void Validate_ShouldRejectOnlyTheUnmappedRow_WhenValidationIsAtomic()
    {
        var source = Source("north");
        var first = Category(source, SyncCategoryType.Fruit);
        var unmapped = Category(source, SyncCategoryType.Stalls);
        var last = Category(Source("south"), SyncCategoryType.Fruit);

        var result = Validate([first, unmapped, last], Categories, Except(unmapped));

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(1);
    }

    [Fact]
    public void Validate_ShouldCountAnUnmappedRowInItsDuplicateGroup_AndSendOnlyTheOtherRowToWrite()
    {
        var source = Source("north");
        var first = Category(source, SyncCategoryType.Fruit);
        var unmapped = Category(Source("north"), SyncCategoryType.Fruit);
        var other = Category(source, SyncCategoryType.Stalls);

        var result = Validate([first, unmapped, other], Categories, Except(unmapped), PerItem);

        result.ValidIndices.Should().Equal(2);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 1);
        Fields(result.Failures[0]).Should().ContainSingle().Which.Code.Should().Be("DuplicateKey");
        Fields(result.Failures[1]).Select(field => field.Code).Should().Equal("UnmappedCategory", "DuplicateKey");
    }

    [Fact]
    public void Validate_ShouldCountAnUnmappedFirstRowInItsDuplicateGroup()
    {
        var first = Category(Source("north"), SyncCategoryType.Fruit);
        var second = Category(Source("north"), SyncCategoryType.Fruit);
        var other = Category(Source("north"), SyncCategoryType.Stalls);

        var result = Validate([first, second, other], Categories, Except(first), PerItem);

        result.ValidIndices.Should().Equal(2);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 1);
        Fields(result.Failures[0]).Select(field => field.Code).Should().Equal("UnmappedCategory", "DuplicateKey");
        Fields(result.Failures[1]).Should().ContainSingle().Which.Code.Should().Be("DuplicateKey");
    }

    [Fact]
    public void Validate_ShouldMergeTheUnmappedFieldWithTheFieldErrorsOfOneRow()
    {
        var invalid = Category(Source("north") with { Key = new ContentSourceKey("Invalid-key") }, SyncCategoryType.Fruit);

        var result = Validate([invalid], Categories, Except(invalid), PerItem);

        result.ValidIndices.Should().BeEmpty();
        var fields = Fields(result.Failures.Should().ContainSingle().Which);
        fields.Select(field => field.Code).Should().Equal("RegularExpressionValidator", "UnmappedCategory");
    }

    [Fact]
    public void Validate_ShouldGiveEachRowOneDiagnosticWithEveryErrorItHas()
    {
        var source = Source("north");
        var both = Category(source with { Key = new ContentSourceKey("Invalid-key") }, SyncCategoryType.Fruit);
        var twin = Category(source with { Key = new ContentSourceKey("Invalid-key") }, SyncCategoryType.Fruit);

        var result = Validate([both, twin], Categories, Except(both), PerItem);

        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 1);
        Fields(result.Failures[0]).Select(field => field.Code).Should()
            .Equal("RegularExpressionValidator", "UnmappedCategory", "DuplicateKey");
        Fields(result.Failures[1]).Select(field => field.Code).Should().Equal("RegularExpressionValidator", "DuplicateKey");
    }

    [Fact]
    public void Validate_ShouldAskForTheRowErrorOncePerNonNullRow_AtItsOriginalPosition()
    {
        var source = Source("north");
        var first = Category(source, SyncCategoryType.Fruit);
        var twin = Category(source, SyncCategoryType.Fruit);
        var unmapped = Category(source, SyncCategoryType.Stalls);
        List<ContentSourceCategoryEntity> asked = [];

        var result = Validate(
            [null!, first, twin, null!, unmapped], Categories,
            row => { asked.Add(row); return Except(unmapped)(row); }, PerItem);

        asked.Should().HaveCount(3).And.ContainInOrder(first, twin, unmapped);
        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 1, 2, 3, 4);
        Fields(result.Failures[0]).Should().ContainSingle().Which.Code.Should().Be("MissingItem");
        Fields(result.Failures[4]).Should().ContainSingle().Which.Code.Should().Be("UnmappedCategory");
    }

    [Fact]
    public void Validate_ShouldAcceptAMappedRange_AndAnEmptyCategoryRange()
    {
        var row = Category(Source("north"), SyncCategoryType.Fruit);

        var mapped = Validate([row], Categories, NoRowError);
        var empty = Validate([], Categories, static _ => ContentSourceCategoryErrors.UnmappedCategory());

        mapped.ValidIndices.Should().Equal(0);
        mapped.Failures.Should().BeEmpty();
        empty.ValidIndices.Should().BeEmpty();
        empty.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRejectAMissingRowErrorSelector()
    {
        Assert.Throws<ArgumentNullException>(() => Validate([], Categories, null!));
    }

    private static Func<ContentSourceCategoryEntity, FieldError?> Except(ContentSourceCategoryEntity unmapped) =>
        row => ReferenceEquals(row, unmapped) ? ContentSourceCategoryErrors.UnmappedCategory() : null;

    private static ContentSourceCategoryEntity<SyncCategoryType> Category(ContentSourceEntity source, SyncCategoryType member) =>
        new(Guid.CreateVersion7(), source, member);

    private static IReadOnlyList<FieldError> Fields(IndexedRangeWriteFailureModel failure)
    {
        failure.Type.Should().Be(RangeWriteFailureType.Validation);
        return failure.Error.Should().BeOfType<ValidationError>().Which.Failures;
    }

    /// <summary>Holds no context, so a refused policy must not reach the store.</summary>
    private static PostgresContentPublisherRepository Repository() =>
        new(null!, Publishers, new UtcClock(TimeProvider.System), NullLogger<PostgresContentPublisherRepository>.Instance);

    private static RangeValidation Validate(
        IReadOnlyList<ContentPublisherEntity> rows,
        IValidator<ContentPublisherEntity> validator,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default) =>
        UpsertRangeValidator.Validate<ContentPublisherEntity, Guid, OrganizationKey>(
            rows, validator, static row => row.Key, nameof(ContentPublisherEntity.Key), static _ => null, options,
            cancellationToken);

    private static RangeValidation Validate(
        IReadOnlyList<ContentSourceEntity> rows,
        IValidator<ContentSourceEntity> validator,
        UpsertRangeOptions options = default) =>
        UpsertRangeValidator.Validate<ContentSourceEntity, Guid, ContentSourceKey>(
            rows, validator, static row => row.Key, nameof(ContentSourceEntity.Key), static _ => null, options);

    private static RangeValidation Validate(
        IReadOnlyList<ContentSourceCategoryEntity> rows,
        IValidator<ContentSourceCategoryEntity> validator,
        Func<ContentSourceCategoryEntity, FieldError?> rowErrorOf,
        UpsertRangeOptions options = default) =>
        UpsertRangeValidator.Validate<ContentSourceCategoryEntity, Guid, (ContentSourceKey, string)>(
            rows, validator, static row => (row.ContentSourceKey, row.ExternalKey),
            nameof(ContentSourceCategoryEntity.ExternalKey), rowErrorOf, options);

    private static ContentPublisherEntity Publisher(string key) => new()
    {
        Id = Guid.CreateVersion7(), Key = new OrganizationKey(key), Name = key, Description = "A publisher.",
        LogoFileId = Guid.CreateVersion7(),
    };

    private static ContentSourceEntity Source(string key) => new()
    {
        Id = Guid.CreateVersion7(), Key = new ContentSourceKey(key), Name = key,
        ContentPublisherId = Guid.CreateVersion7(),
        ContentPublisherKey = new OrganizationKey("market"), Url = new Uri($"https://{key}.example/"),
        PlatformInstanceType = PlatformInstanceType.Other, ReadMethod = ContentSourceReadMethod.Page,
    };

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    private enum NorthCategoryType
    {
        [EnumRoute("/fruit/")]
        FreshFruit = 1,
    }

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    private enum SouthCategoryType
    {
        [EnumRoute("/produce/fruit/")]
        FreshFruit = 7,
    }

    private sealed class UnreadableList : IReadOnlyList<ContentPublisherEntity>
    {
        public int Count => throw new InvalidOperationException();
        public ContentPublisherEntity this[int index] => throw new InvalidOperationException();
        public IEnumerator<ContentPublisherEntity> GetEnumerator() => throw new InvalidOperationException();
        IEnumerator IEnumerable.GetEnumerator() => throw new InvalidOperationException();
    }
}
