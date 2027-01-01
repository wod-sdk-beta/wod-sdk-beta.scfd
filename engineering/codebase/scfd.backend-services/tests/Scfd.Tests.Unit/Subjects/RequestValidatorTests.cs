using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Validators;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Validators;

namespace Scfd.Tests.Unit.Subjects;

/// <summary>Checks the path and the code of each rule of the subject reads and requests at its edges.</summary>
public sealed class RequestValidatorTests
{
    private static readonly IValidator<SubjectSearchPage> Search = Adapt(new SubjectSearchPageValidator());
    private static readonly IValidator<SubjectPostsPage> Posts = Adapt(new SubjectPostsPageValidator());
    private static readonly IValidator<SubjectCalendarWindow> Calendar = Adapt(new SubjectCalendarWindowValidator());
    private static readonly IValidator<SubjectFeedPage> Feed = Adapt(new SubjectFeedPageValidator());

    [Fact]
    public void Search_ShouldNameTheParameterAndTheCode_AtEachEdge()
    {
        var page = new SubjectSearchPage(null, null, null, null, 20, null);
        var longest = new string('q', SubjectQueryRules.MaxQueryLength);

        Check(page, null);
        Check(page with { SearchText = "Visa", Year = 2024, Type = "event", Domain = "style-fashion" }, null);
        Check(page with { SearchText = " " + longest + " ", Type = " Listing ", Domain = " Style-Fashion " }, null);
        Check(page with { SearchText = "  ", Type = "", Domain = "  " }, null);
        Check(page with { SearchText = longest + "q" }, "q subjects.query_length");
        Check(page with { SearchText = "q\0" }, "q StorableTextValidator");
        Check(page with { SearchText = "q\ufffe" }, "q search.text_unreadable");
        Check(page with { Year = SubjectQueryRules.MinYear }, null);
        Check(page with { Year = SubjectQueryRules.MaxYear }, null);
        Check(page with { Year = SubjectQueryRules.MinYear - 1 }, "Year subjects.year_out_of_range");
        Check(page with { Year = SubjectQueryRules.MaxYear + 1 }, "Year subjects.year_out_of_range");
        Check(page with { Type = "news" }, "Type subjects.type_unknown");
        Check(page with { Type = "0" }, "Type subjects.type_unknown");
        Check(page with { Domain = "style fashion" }, "Domain subjects.domain_malformed");
        Check(page with { Domain = "style/" }, "Domain subjects.domain_malformed");
        Check(page with { Limit = 1 }, null);
        Check(page with { Limit = SubjectRouteConstants.MaxSearchLimit }, null);
        Check(page with { Limit = 0 }, "Limit request.limit_out_of_range");
        Check(page with { Limit = SubjectRouteConstants.MaxSearchLimit + 1 }, "Limit request.limit_out_of_range");
        Check(page with { Cursor = "" }, null);
        Check(page with { Cursor = "not-a-cursor" }, "Cursor subjects.cursor_invalid");
        Check(new("q", 1, "x", "x y", 0, "not-a-cursor"),
            "Year subjects.year_out_of_range|Type subjects.type_unknown|Domain subjects.domain_malformed|Limit request.limit_out_of_range"
            + "|Cursor subjects.cursor_with_query");

        static void Check(SubjectSearchPage page, string? expected)
        {
            Codes(Search.Check(page)).Should().Equal(Expect(expected), page.ToString());
        }
    }

    [Fact]
    public void PostsPage_ShouldNameTheParameterAndTheCode_AtEachEdge()
    {
        var page = new SubjectPostsPage(null, null, 50);

        Check(page, null);
        Check(page with { Role = "report", Year = 2024, Limit = SubjectRouteConstants.MaxPostsLimit }, null);
        Check(page with { Role = " Announcement " }, null);
        Check(page with { Role = "" }, null);
        Check(page with { Role = "99" }, "Role subjects.role_unknown");
        Check(page with { Year = 1899 }, "Year subjects.year_out_of_range");
        Check(page with { Limit = 0 }, "Limit request.limit_out_of_range");
        Check(page with { Limit = SubjectRouteConstants.MaxPostsLimit + 1 }, "Limit request.limit_out_of_range");
        Posts.Check(page with { Role = "x" })!.Message.Should().Be("The role is one of announcement, update, report, mention, unsure.");

        static void Check(SubjectPostsPage page, string? expected)
        {
            Codes(Posts.Check(page)).Should().Equal(Expect(expected), page.ToString());
        }
    }

    [Fact]
    public void CalendarWindow_ShouldTakeBothDays_InOrderAndWithinAYear()
    {
        var first = new DateOnly(2026, 1, 1);
        var window = new SubjectCalendarWindow(first, first, null, null);

        Check(window, null);
        Check(window with { To = first.AddDays(SubjectRouteConstants.MaxCalendarDays), Type = "event" }, null);
        Check(window with { From = null }, "From subjects.calendar_days_missing");
        Check(window with { To = null }, "To subjects.calendar_days_missing");
        Check(window with { From = null, To = null }, "From subjects.calendar_days_missing|To subjects.calendar_days_missing");
        Check(window with { To = first.AddDays(-1) }, "To subjects.calendar_reversed");
        Check(window with { To = first.AddDays(SubjectRouteConstants.MaxCalendarDays + 1) }, "To subjects.calendar_too_long");
        Check(window with { Type = "x", Domain = "x y" }, "Type subjects.type_unknown|Domain subjects.domain_malformed");

        static void Check(SubjectCalendarWindow window, string? expected)
        {
            Codes(Calendar.Check(window)).Should().Equal(Expect(expected), window.ToString());
        }
    }

    [Fact]
    public void FeedPage_ShouldNameTheParameterAndTheCode_AtEachEdge()
    {
        var page = new SubjectFeedPage(null, null, 1);

        Check(page, null);
        Check(page with { Type = "listing", Domain = "real-estate", Limit = SubjectRouteConstants.MaxEventsLimit }, null);
        Check(page with { Limit = 0 }, "Limit request.limit_out_of_range");
        Check(page with { Limit = SubjectRouteConstants.MaxEventsLimit + 1 }, "Limit request.limit_out_of_range");
        Check(page with { Type = "x", Domain = "Style/" }, "Type subjects.type_unknown|Domain subjects.domain_malformed");

        static void Check(SubjectFeedPage page, string? expected)
        {
            Codes(Feed.Check(page)).Should().Equal(Expect(expected), page.ToString());
        }
    }

    [Fact]
    public void OperatorSearch_ShouldNameAText_AndTakeTheFiltersOfThePublicOne()
    {
        var validator = Adapt(new SubjectSearchRequestValidator());
        var request = new SubjectSearchRequest { Query = "Visa" };

        Check(request, null);
        Check(request with { Query = new string('q', SubjectQueryRules.MaxQueryLength), Limit = SubjectRouteConstants.MaxSearchLimit }, null);
        Check(request with { SubjectType = " Event ", Domain = " Style-Fashion " }, null);
        Check(request with { SubjectType = " ", Domain = " " }, null);
        Check(request with { Query = "  " }, "Query subjects.query_length");
        Check(request with { Query = new string('q', SubjectQueryRules.MaxQueryLength + 1) }, "Query subjects.query_length");
        Check(request with { Query = "q\0" }, "Query StorableTextValidator");
        Check(request with { SubjectType = "news" }, "SubjectType subjects.type_unknown");
        Check(request with { Domain = "x y" }, "Domain subjects.domain_malformed");
        Check(request with { Limit = 0 }, "Limit request.limit_out_of_range");
        Check(request with { Limit = SubjectRouteConstants.MaxSearchLimit + 1 }, "Limit request.limit_out_of_range");

        void Check(SubjectSearchRequest value, string? expected)
        {
            Codes(validator.Check(value)).Should().Equal(Expect(expected), value.ToString());
        }
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(SubjectBackfillRequest.MaxLimit, null)]
    [InlineData(0, "Limit request.limit_out_of_range")]
    [InlineData(SubjectBackfillRequest.MaxLimit + 1, "Limit request.limit_out_of_range")]
    public void Backfill_ShouldQueueWithinItsLimit(int limit, string? expected)
    {
        Codes(Adapt(new SubjectBackfillRequestValidator()).Check(new() { Limit = limit })).Should().Equal(Expect(expected));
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
