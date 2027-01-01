using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Paging.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Validators;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace Scfd.Tests.Unit.Search;

/// <summary>Checks the path and the code of each search rule at its edges; a path is the query parameter's name.</summary>
public sealed class RequestValidatorTests
{
    private static readonly DateOnly Day = new(2026, 10, 17);
    private static readonly Guid Id = Guid.CreateVersion7();

    private static readonly IValidator<PostSearchStartQuery> Start = Adapt(new PostSearchStartQueryValidator());
    private static readonly IValidator<PostSearchSavedPage> Saved = Adapt(new PostSearchSavedPageValidator());

    private static readonly PostSearchStartQuery Query = new()
    {
        SearchText = "a", ModeType = PostSearchModeType.Text, Pagination = Page(0, 5), ContentSourceFilter = new(),
        ShouldIncludeAnswer = false, HasRepeatedDateFields = false,
    };

    [Fact]
    public void Page_ShouldStartAtZeroAndHoldOneToFiveHundred()
    {
        Check(Query with { Pagination = Page(0, 1) }, null);
        Check(Query with { Pagination = Page(0, 500) }, null);
        Check(Query with { Pagination = Page(0, 0) }, "PageSize InclusiveBetweenValidator");
        Check(Query with { Pagination = Page(0, 501) }, "PageSize InclusiveBetweenValidator");
        Check(Query with { Pagination = Page(-1, 5) }, "PageToken GreaterThanOrEqualValidator");
        Check(Query with { Pagination = Page(1, 5) }, "PageToken search.page_token_not_first");
    }

    [Theory]
    [InlineData("a", null)]
    [InlineData("", "SearchText NotEmptyValidator")]
    [InlineData("  ", "SearchText NotEmptyValidator")]
    [InlineData("a\0", "SearchText StorableTextValidator")]
    [InlineData("a\ufffe", "SearchText search.text_unreadable")]
    [InlineData("a\uffff", null)]
    public void SearchText_ShouldBeATextTheSearchReads(string text, string? expected)
    {
        Check(Query with { SearchText = text }, expected);
    }

    // An attribute cannot hold half of a surrogate pair, so this text is built here.
    [Fact]
    public void SearchText_ShouldRefuseHalfOfASurrogatePair()
    {
        Check(Query with { SearchText = "a" + '\ud800' }, "SearchText StorableTextValidator");
    }

    [Fact]
    public void SearchText_ShouldHoldFourHundredCharacters_AndBeLeftOutOnlyByAListingBrowse()
    {
        var listing = new RealEstateSearchFilter(RealEstateListingType.Apartment);

        Check(Query with { SearchText = new string('s', PostSearchQuery.MaxSearchTextLength) }, null);
        Check(Query with { SearchText = new string('s', PostSearchQuery.MaxSearchTextLength + 1) }, "SearchText MaximumLengthValidator");
        Check(Query with { SearchText = "", RealEstate = listing }, null);
        Check(Query with { SearchText = "", RealEstate = listing, ModeType = PostSearchModeType.Ai }, "SearchText NotEmptyValidator");
    }

    [Fact]
    public void ModeKindAndTag_ShouldBeKnownAndBounded()
    {
        Check(Query with { ModeType = (PostSearchModeType)99 }, "ModeType EnumValidator");
        Check(Query with { ShouldIncludeAnswer = true }, "ShouldIncludeAnswer search.answers_need_ai_mode");
        Check(Query with { ShouldIncludeAnswer = true, ModeType = PostSearchModeType.Ai }, null);
        Check(Query with { Type = PostSearchType.Event }, null);
        Check(Query with { Type = (PostSearchType)99 }, "Type search.kind_invalid");
        Check(Query with { Tag = new string('t', PostSearchQuery.MaxTagLength) }, null);
        Check(Query with { Tag = "  " }, null);
        Check(Query with { Tag = new string('t', PostSearchQuery.MaxTagLength + 1) }, "Tag MaximumLengthValidator");
        Check(Query with { Tag = "t\0" }, "Tag StorableTextValidator");
    }

    [Fact]
    public void SourceFilter_ShouldHoldIds_AndExcludeNothingItIncludes()
    {
        Check(Filtered(new() { IncludeContentSourceIds = [Id], ExcludeContentSourceIds = [Guid.CreateVersion7()] }), null);
        Check(Filtered(new() { IncludeContentSourceIds = [Id, Guid.Empty] }), "IncludeContentSourceIds search.filter_ids_invalid");
        Check(Filtered(new() { ExcludeContentSourceIds = null! }), "ExcludeContentSourceIds search.filter_ids_invalid");
        Check(Filtered(new() { IncludeContentPublisherIds = [Guid.Empty] }), "IncludeContentPublisherIds search.filter_ids_invalid");
        Check(Filtered(new() { ExcludeContentPublisherIds = [Guid.Empty] }), "ExcludeContentPublisherIds search.filter_ids_invalid");
        Check(Filtered(new() { IncludeContentSourceIds = [Id], ExcludeContentSourceIds = [Id] }),
            "ExcludeContentSourceIds search.filter_contradicts");
        Check(Filtered(new() { IncludeContentPublisherIds = [Id], ExcludeContentPublisherIds = [Id] }),
            "ExcludeContentPublisherIds search.filter_contradicts");
        Check(Filtered(null!), " NotNullValidator");

        static PostSearchStartQuery Filtered(PostSearchSourceFilter filter)
        {
            return Query with { ContentSourceFilter = filter };
        }
    }

    [Fact]
    public void ListingFilter_ShouldHoldKnownValues_AndNoEventDates()
    {
        var listing = new RealEstateSearchFilter(RealEstateListingType.Apartment);

        Check(Query with { RealEstate = listing }, null);
        Check(Query with { RealEstate = listing with { Type = (RealEstateListingType)99 } }, "Type EnumValidator");
        Check(Query with { RealEstate = listing with { TransactionType = (ListingTransactionType)99 } }, "TransactionType EnumValidator");
        Check(Query with { RealEstate = listing with { PropertyUseType = (ListingUseType)99 } }, "PropertyUseType EnumValidator");
        Check(Query with { RealEstate = listing, DateFilter = new(PostSearchDateType.PostDate, Day) }, null);
        Check(Query with { RealEstate = listing, DateFilter = new(PostSearchDateType.EventDate, Day) },
            "DateFilter.Type search.listing_event_date");
    }

    [Fact]
    public void DateFilter_ShouldNameAFieldAndABound_InChronologicalOrder()
    {
        Check(Query, null);
        Check(Dated(new(PostSearchDateType.PostDate, Start: Day)), null);
        Check(Dated(new(PostSearchDateType.CollectedDate, End: Day)), null);
        Check(Dated(new(PostSearchDateType.EventDate, Day, Day)), null);
        Check(Dated(new(null, Day)), "DateFilter.Type search.date_type_unknown");
        Check(Dated(new((PostSearchDateType)99, Day)), "DateFilter.Type search.date_type_unknown");
        Check(Dated(new(PostSearchDateType.PostDate)), "DateFilter.Start search.date_range_empty");
        Check(Dated(new(PostSearchDateType.PostDate, Day, Day.AddDays(-1))), "DateFilter.End search.date_range_reversed");
        // A filter read from repeated fields is not judged beside them.
        Check(Query with { HasRepeatedDateFields = true, DateFilter = new(null), RealEstate = new(RealEstateListingType.Apartment) },
            "dateFilter search.date_filter_repeated");

        static PostSearchStartQuery Dated(PostSearchDateFilter filter)
        {
            return Query with { DateFilter = filter };
        }
    }

    [Fact]
    public void Search_ShouldNameEveryBrokenField_AtOnce()
    {
        Check(
            Query with { SearchText = "", Pagination = Page(1, 0), DateFilter = new(null) },
            "PageSize InclusiveBetweenValidator|PageToken search.page_token_not_first|SearchText NotEmptyValidator|"
            + "DateFilter.Type search.date_type_unknown|DateFilter.Start search.date_range_empty");
    }

    [Fact]
    public void SavedPage_ShouldNameItsSearchAndItsPage_AndNothingOfANewSearch()
    {
        var page = new PostSearchSavedPage { SearchId = Id, PageToken = 0, HasInitialSearchInputs = false, HasRepeatedDateFields = false };

        CheckPage(page, null);
        CheckPage(page with { PageToken = int.MaxValue, PageSize = 1 }, null);
        CheckPage(page with { PageSize = 500 }, null);
        CheckPage(page with { PageSize = 0 }, "PageSize InclusiveBetweenValidator");
        CheckPage(page with { PageSize = 501 }, "PageSize InclusiveBetweenValidator");
        CheckPage(page with { PageToken = -1 }, "PageToken GreaterThanOrEqualValidator");
        CheckPage(page with { SearchId = Guid.Empty }, "SearchId NotEmptyValidator");
        CheckPage(page with { HasInitialSearchInputs = true }, "SearchId search.saved_page_takes_no_filters");
        CheckPage(page with { HasRepeatedDateFields = true }, "dateFilter search.date_filter_repeated");

        static void CheckPage(PostSearchSavedPage page, string? expected)
        {
            Codes(Saved.Check(page)).Should().Equal(Expect(expected), page.ToString());
        }
    }

    private static IndexedPaginationModel Page(int index, int size)
    {
        return new() { PageIndex = index, PageSize = size };
    }

    private static void Check(PostSearchStartQuery query, string? expected)
    {
        Codes(Start.Check(query)).Should().Equal(Expect(expected), query.ToString());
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
