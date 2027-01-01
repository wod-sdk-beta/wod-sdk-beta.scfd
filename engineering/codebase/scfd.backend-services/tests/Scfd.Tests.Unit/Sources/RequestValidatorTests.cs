using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Validators;

namespace Scfd.Tests.Unit.Sources;

/// <summary>Checks the path and the code of each rule of the queries of a source's posts at its edges.</summary>
public sealed class RequestValidatorTests
{
    private static readonly IValidator<ContentSourcePostQuery> Posts = Adapt(new ContentSourcePostQueryValidator());

    public static TheoryData<ContentSourcePostQuery, string?> Queries => new()
    {
        { new(), null },
        { new() { Limit = 1 }, null },
        { new() { Limit = ContentSourcePostQuery.MaxLimit }, null },
        { new() { Limit = 0 }, "Limit InclusiveBetweenValidator" },
        { new() { Limit = ContentSourcePostQuery.MaxLimit + 1 }, "Limit InclusiveBetweenValidator" },
        { new() { Search = Text(ContentSourcePostQuery.MaxSearchLength) }, null },
        { new() { Search = Text(ContentSourcePostQuery.MaxSearchLength + 1) }, "Search MaximumLengthValidator" },
        { new() { Search = "a\0" }, "Search StorableTextValidator" },
        { new() { Search = "a\ufffe" }, null },
        { new() { SortType = ContentSourcePostSortType.Deleted }, null },
        { new() { SortType = (ContentSourcePostSortType)99 }, "SortType EnumValidator" },
        { new() { Cursor = Text(ContentSourcePostQuery.MaxCursorLength) }, null },
        { new() { Cursor = Text(ContentSourcePostQuery.MaxCursorLength + 1) }, "Cursor MaximumLengthValidator" },
        { new() { Filters = null! }, "Filters NotNullValidator" },
        { new() { Filters = Keys(ContentSourcePostQuery.MaxFilters) }, null },
        { new() { Filters = Keys(ContentSourcePostQuery.MaxFilters + 1) }, "Filters MaximumCountValidator" },
        { Filtered(Text(ContentSourcePostQuery.MaxFilterKeyLength), []), null },
        { Filtered(Text(ContentSourcePostQuery.MaxFilterKeyLength + 1), []),
            $"Filters[{Text(ContentSourcePostQuery.MaxFilterKeyLength + 1)}] MaximumLengthValidator" },
        { Filtered("type", null!), null },
        { Filtered("type", [null!, ""]), null },
        { Filtered("type", [.. Enumerable.Repeat("event", ContentSourcePostQuery.MaxFilterValues)]), null },
        { Filtered("type", [.. Enumerable.Repeat("event", ContentSourcePostQuery.MaxFilterValues + 1)]), "Filters[type] MaximumCountValidator" },
        { Filtered("type", [Text(ContentSourcePostQuery.MaxFilterValueLength)]), null },
        { Filtered("type", ["event", Text(ContentSourcePostQuery.MaxFilterValueLength + 1)]), "Filters[type][1] MaximumLengthValidator" },
        { new() { Limit = 0, Search = Text(201), Cursor = Text(1025) },
            "Search MaximumLengthValidator|Limit InclusiveBetweenValidator|Cursor MaximumLengthValidator" },
    };

    [Theory]
    [MemberData(nameof(Queries), DisableDiscoveryEnumeration = true)]
    public void PostQuery_ShouldNameTheMemberAndTheCode_AtEachEdge(ContentSourcePostQuery query, string? expected)
    {
        Codes(Posts.Check(query)).Should().Equal(Expect(expected));
    }

    [Theory]
    [MemberData(nameof(Queries), DisableDiscoveryEnumeration = true)]
    public void ProcessedQuery_ShouldTakeTheRulesOfThePostQuery(ContentSourcePostQuery query, string? expected)
    {
        var processed = new ContentSourceProcessedQuery
        {
            Search = query.Search, Filters = query.Filters, SortType = query.SortType, Limit = query.Limit, Cursor = query.Cursor,
        };

        Codes(Adapt(new ContentSourceProcessedQueryValidator()).Check(processed)).Should().Equal(Expect(expected));
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(500, null)]
    [InlineData(0, "Limit request.limit_out_of_range")]
    [InlineData(501, "Limit request.limit_out_of_range")]
    public void PostList_ShouldTakeOneToFiveHundred(int limit, string? expected)
    {
        Codes(Adapt(new ContentSourcePostListPageValidator()).Check(new(limit))).Should().Equal(Expect(expected));
    }

    private static string Text(int length)
    {
        return new('x', length);
    }

    private static Dictionary<string, IReadOnlyList<string>> Keys(int count)
    {
        return Enumerable.Range(0, count).ToDictionary(index => "k" + index, _ => (IReadOnlyList<string>)[]);
    }

    private static ContentSourcePostQuery Filtered(string key, IReadOnlyList<string> values)
    {
        return new() { Filters = new Dictionary<string, IReadOnlyList<string>> { [key] = values } };
    }

    private static IEnumerable<string> Codes(ValidationError? error)
    {
        // An argument the rule never gave stays in the sentence as its name in braces.
        (error?.Message ?? string.Empty).Should().NotContain("{");
        return error is null ? [] : error.Failures.Select(failure => $"{failure.Property} {failure.Code}");
    }

    private static string[] Expect(string? expected)
    {
        return expected is null ? [] : expected.Split('|');
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }
}
