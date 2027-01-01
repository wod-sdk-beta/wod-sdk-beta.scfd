using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Validators;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging.Validators;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Validators;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Validators;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Posts;

/// <summary>Checks the path and the code of each post, processing and run rule at its edges.</summary>
public sealed class RequestValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly IUtcClock Clock = new UtcClock(new FakeTimeProvider(Now));

    [Fact]
    public void SaveCaptureRequest_ShouldNameTheFieldAndTheCode_AtEachEdgeOfTheCapture()
    {
        var valid = Capture();
        string tooLong = new('t', PostCaptureConstants.MaxTextLength + 1);

        Check(valid, null);
        Check(valid with { ExternalKey = " " }, "Capture.ExternalKey NotEmptyValidator");
        Check(valid with { ExternalKey = new string('k', PostCaptureConstants.MaxKeyLength) }, null);
        Check(valid with { ExternalKey = new string('k', PostCaptureConstants.MaxKeyLength + 1) }, "Capture.ExternalKey MaximumLengthValidator");
        Check(valid with { Url = "ftp://host/a" }, "Capture.Url posts.url_not_web");
        Check(valid with { RequestUrl = "https://user:secret@host/a" }, "Capture.RequestUrl posts.url_not_web");
        Check(valid with { FinalUrl = null! }, "Capture.FinalUrl posts.url_not_web");
        Check(valid with { Url = "https://host/" + new string('a', 50_000) }, null);
        Check(valid with { Url = tooLong }, "Capture.Url MaximumLengthValidator");
        Check(valid with { RoleType = (LinkRoleType)99 }, "Capture.RoleType EnumValidator");
        Check(valid with { CapturedAtUtc = Now.ToOffset(TimeSpan.FromHours(5)) }, "Capture.CapturedAtUtc posts.captured_at_not_utc");
        Check(valid with { ContentProjection = "" }, null);
        Check(valid with { ContentProjection = null! }, "Capture.ContentProjection NotNullValidator");
        Check(valid with { HttpStatus = short.MaxValue }, null);
        Check(valid with { HttpStatus = short.MaxValue + 1 }, "Capture.HttpStatus InclusiveBetweenValidator");
        Check(valid with { Body = ReadOnlyMemory<byte>.Empty, ContentProjection = "with\0nul" }, null);
        Check(valid with { OriginKey = new string('o', PostCaptureConstants.MaxKeyLength + 1) }, "Capture.OriginKey MaximumLengthValidator");
        Check(valid with { Media = null! }, null);
        Check(valid with { Media = [null!] }, "Capture.Media[0] NotNullValidator");
        Check(valid with { Links = [new CaptureLink { Url = tooLong }] }, "Capture.Links[0].Url MaximumLengthValidator");
        Check(valid with { Warnings = null! }, "Capture.Warnings NotNullValidator");
        Check(valid with { Warnings = ["one", null!] }, "Capture.Warnings[1] NotNullValidator");

        static void Check(Capture capture, string? expected)
        {
            Codes(Saved(capture, Envelope())).Should().Equal(Expect(expected));
        }
    }

    [Fact]
    public void SaveCaptureRequest_ShouldNameTheFieldAndTheCode_AtEachEdgeOfTheEnvelope()
    {
        var valid = Envelope();
        string tooLong = new('t', PostCaptureConstants.MaxTextLength + 1);

        Check(valid, null);
        Check(valid with { Title = tooLong }, "Envelope.Title MaximumLengthValidator");
        Check(valid with { Author = new PostAuthor { Name = tooLong } }, "Envelope.Author.Name MaximumLengthValidator");
        Check(valid with { Language = new PostLanguage { Code = new string('l', PostCaptureConstants.MaxLanguageLength) } }, null);
        Check(valid with { Language = new PostLanguage { Code = new string('l', PostCaptureConstants.MaxLanguageLength + 1) } },
            "Envelope.Language.Code MaximumLengthValidator");
        Check(valid with { Media = null!, SourceTags = null!, Flags = null!, Extras = null!, FieldSources = null! }, null);
        Check(valid with { SourceTags = [null!] }, "Envelope.SourceTags[0] NotNullValidator");
        Check(valid with { Extras = Listing("""{"property":{"type":"apartment,house"}}""") }, "Envelope.Extras[listing] posts.listing_value_combined");
        Check(valid with { Extraction = null! }, "Envelope.Extraction NotNullValidator");

        static void Check(PostEnvelope envelope, string? expected)
        {
            Codes(Saved(Capture(), envelope)).Should().Equal(Expect(expected));
        }
    }

    [Fact]
    public void SaveCaptureRequest_ShouldNameEveryMissingPart()
    {
        Codes(Saved(null!, null!)).Should().Equal("Capture NotNullValidator", "Envelope NotNullValidator");
    }

    [Theory]
    [InlineData(5, null)]
    [InlineData(6, "Capture.CapturedAtUtc posts.captured_at_ahead")]
    public void SavePostCaptureCommand_ShouldRefuseACaptureAheadOfTheClock(int minutes, string? expected)
    {
        var validator = Adapt(new SavePostCaptureCommandValidator(new SaveCaptureRequestValidator(), Clock));
        var request = new SaveCaptureRequest
        {
            ContentSourceId = Guid.NewGuid(), Capture = Capture() with { CapturedAtUtc = Now.AddMinutes(minutes) }, Envelope = Envelope(),
        };

        Codes(validator.Check(new SavePostCaptureCommand(request))).Should().Equal(Expect(expected));
    }

    [Fact]
    public void LinkObservation_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var valid = new LinkObservation { ExternalKey = "k", SignalType = LinkSignalType.Present, Reason = "seen_again" };

        Check(valid, null);
        Check(valid with { ExternalKey = "" }, "ExternalKey NotEmptyValidator");
        Check(valid with { Reason = "gone" }, "Reason posts.observation_reason_unsupported");
        Check(valid with { Reason = null! }, "Reason posts.observation_reason_unsupported");
        Check(valid with { SignalType = (LinkSignalType)99 }, "SignalType EnumValidator");
        Check(valid with { HttpStatus = short.MinValue - 1 }, "HttpStatus InclusiveBetweenValidator");
        Check(valid with { ObservedAtUtc = Now.ToOffset(TimeSpan.FromHours(5)) }, "ObservedAtUtc posts.observed_at_not_utc");
        Check(valid with { ObservedAtUtc = Now.AddMinutes(5) }, null);
        Check(valid with { ObservedAtUtc = Now.AddMinutes(5).AddTicks(1) }, "ObservedAtUtc posts.observed_at_ahead");

        static void Check(LinkObservation observation, string? expected)
        {
            Codes(Adapt(new LinkObservationValidator(Clock)).Check(observation)).Should().Equal(Expect(expected));
        }
    }

    [Fact]
    public void MergeAndPageRequests_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var one = Guid.NewGuid();
        var merge = Adapt(new MergePostsRequestValidator());
        var list = Adapt(new PostListPageValidator());
        var processing = Adapt(new PostProcessingPageValidator());

        Codes(merge.Check(new MergePostsRequest { SurvivorId = one, LoserId = Guid.NewGuid() })).Should().BeEmpty();
        Codes(merge.Check(new MergePostsRequest { SurvivorId = one, LoserId = one })).Should().Equal("LoserId post_merges.same_post");
        Codes(list.Check(new PostListPage(1))).Should().BeEmpty();
        Codes(list.Check(new PostListPage(PostListPage.MaxLimit))).Should().BeEmpty();
        Codes(list.Check(new PostListPage(0))).Should().Equal("Limit request.limit_out_of_range");
        Codes(list.Check(new PostListPage(PostListPage.MaxLimit + 1))).Should().Equal("Limit request.limit_out_of_range");
        Codes(processing.Check(new PostProcessingPage(1))).Should().BeEmpty();
        Codes(processing.Check(new PostProcessingPage(PostProcessingPage.MaxLimit))).Should().BeEmpty();
        Codes(processing.Check(new PostProcessingPage(0))).Should().Equal("Limit request.limit_out_of_range");
        Codes(processing.Check(new PostProcessingPage(PostProcessingPage.MaxLimit + 1))).Should().Equal("Limit request.limit_out_of_range");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    public void BackfillRequests_ShouldTakeTheLimitsOfOneCall(int limit, bool isValid)
    {
        string[] expected = isValid ? [] : ["Limit request.limit_out_of_range"];

        Codes(Adapt(new PostTagsBackfillRequestValidator()).Check(new PostTagsBackfillRequest { Limit = limit })).Should().Equal(expected);
        Codes(Adapt(new PostExtractionBackfillRequestValidator()).Check(new PostExtractionBackfillRequest { Limit = limit })).Should().Equal(expected);
    }

    [Fact]
    public void PostReportWindow_ShouldStartBeforeNow()
    {
        var validator = Adapt(new PostReportWindowValidator(Clock));

        Codes(validator.Check(new PostReportWindow(null))).Should().BeEmpty();
        Codes(validator.Check(new PostReportWindow(Now.AddTicks(-1)))).Should().BeEmpty();
        Codes(validator.Check(new PostReportWindow(Now))).Should().Equal("SinceUtc posts.report_starts_late");
    }

    [Fact]
    public void PostRerunRequest_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var valid = new PostRerunRequest { PostIds = [Guid.NewGuid()] };

        Check(valid, null);
        Check(new PostRerunRequest { ShouldIncludeAllContentSources = true }, null);
        Check(new PostRerunRequest(), "PostIds processing.scope_ambiguous");
        Check(valid with { ShouldIncludeAllContentSources = true }, "PostIds processing.scope_ambiguous");
        Check(valid with { PostIds = Ids(PostReprocessingConstants.MaxPosts) }, null);
        Check(valid with { PostIds = Ids(PostReprocessingConstants.MaxPosts + 1) }, "PostIds processing.too_many_posts");
        Check(valid with { PostIds = null!, ShouldIncludeAllContentSources = true }, "PostIds NotNullValidator");
        Check(new PostRerunRequest { ContentSourceIds = Ids(PostReprocessingConstants.MaxContentSources + 1) },
            "ContentSourceIds processing.too_many_sources");
        Check(valid with { UseCases = ["post-tags", "post-tags"] }, null);
        Check(valid with { UseCases = ["post-tags", "other", null!] },
            "UseCases[1] processing.use_cases_unknown|UseCases[2] NotNullValidator");
        Check(valid with { PromptBefore = 1 }, null);
        Check(valid with { PromptBefore = 0 }, "PromptBefore processing.prompt_version_not_positive");
        Check(valid with { RequestedBy = " " + new string('r', PostReprocessingConstants.MaxRequestedByLength) + " " }, null);
        Check(valid with { RequestedBy = new string('r', PostReprocessingConstants.MaxRequestedByLength + 1) }, "RequestedBy MaximumLengthValidator");
        Check(valid with { RequestedBy = "r\0" }, "RequestedBy StorableTextValidator");

        static void Check(PostRerunRequest request, string? expected)
        {
            Codes(Adapt(new PostRerunRequestValidator()).Check(request)).Should().Equal(Expect(expected));
        }
    }

    [Fact]
    public void PostEvalSetRequest_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var valid = new PostEvalSetRequest { Set = "set-1", UseCase = "post-tags" };

        Check(valid, null);
        Check(valid with { Set = "Set" }, "Set processing.eval_set_key_malformed");
        Check(valid with { Set = null! }, "Set processing.eval_set_key_malformed");
        Check(valid with { Set = new string('s', PostReprocessingConstants.MaxSetKeyLength) }, null);
        Check(valid with { Set = new string('s', PostReprocessingConstants.MaxSetKeyLength + 1) }, "Set MaximumLengthValidator");
        Check(valid with { UseCase = "other" }, "UseCase processing.use_case_unknown");
        Check(valid with { Sample = 0 }, "Sample processing.sample_out_of_range");
        Check(valid with { Sample = PostReprocessingConstants.MaxSample }, null);
        Check(valid with { Sample = PostReprocessingConstants.MaxSample + 1 }, "Sample processing.sample_out_of_range");
        Check(valid with { ContentSourceIds = Ids(PostReprocessingConstants.MaxContentSources + 1) }, "ContentSourceIds processing.too_many_sources");
        Check(valid with { Expected = "other" }, "Expected processing.expected_unknown");
        Check(valid with { ScoreFields = ["a", null!, ""] }, null);
        Check(valid with { ScoreFields = null! }, "ScoreFields NotNullValidator");
        Check(valid with { ScoreFields = [new string('f', PostReprocessingConstants.MaxScoreFieldLength + 1)] },
            "ScoreFields[0] MaximumLengthValidator");
        Check(valid with { Note = new string('n', PostReprocessingConstants.MaxNoteLength) }, null);
        Check(valid with { Note = new string('n', PostReprocessingConstants.MaxNoteLength + 1) }, "Note MaximumLengthValidator");

        static void Check(PostEvalSetRequest request, string? expected)
        {
            Codes(Adapt(new PostEvalSetRequestValidator()).Check(request)).Should().Equal(Expect(expected));
        }
    }

    [Fact]
    public void RunRequests_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var start = Adapt(new StartRunRequestValidator());
        var pace = Adapt(new SetReadingPaceRequestValidator());

        Codes(start.Check(new StartRunRequest { PipelineId = Guid.NewGuid(), Type = WorkType.Check })).Should().BeEmpty();
        Codes(start.Check(new StartRunRequest { PipelineId = Guid.NewGuid(), Type = (WorkType)99 })).Should().Equal("Type runs.work_kind_unknown");
        Codes(pace.Check(new SetReadingPaceRequest { MinDelayMs = ReadingPaceConstants.MinDelayMs })).Should().BeEmpty();
        Codes(pace.Check(new SetReadingPaceRequest { MinDelayMs = ReadingPaceConstants.MaxDelayMs })).Should().BeEmpty();
        Codes(pace.Check(new SetReadingPaceRequest { MinDelayMs = ReadingPaceConstants.MinDelayMs - 1 }))
            .Should().Equal("MinDelayMs content_sources.reading_pace_out_of_range");
        Codes(pace.Check(new SetReadingPaceRequest { MinDelayMs = ReadingPaceConstants.MaxDelayMs + 1 }))
            .Should().Equal("MinDelayMs content_sources.reading_pace_out_of_range");
    }

    private static ValidationError? Saved(Capture capture, PostEnvelope envelope)
    {
        return Adapt(new SaveCaptureRequestValidator())
            .Check(new SaveCaptureRequest { ContentSourceId = Guid.NewGuid(), Capture = capture, Envelope = envelope });
    }

    private static Capture Capture()
    {
        return new()
        {
            ExternalKey = "k", Url = "https://host/a", RequestUrl = "https://host/a", FinalUrl = "https://host/a",
            CapturedAtUtc = Now, Body = new byte[] { 1 }, ContentProjection = "a",
        };
    }

    private static PostEnvelope Envelope()
    {
        return new()
        {
            Title = "t", Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
    }

    private static Dictionary<string, JsonElement> Listing(string json)
    {
        return new() { ["listing"] = JsonDocument.Parse(json).RootElement.Clone() };
    }

    private static Guid[] Ids(int count)
    {
        return [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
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
}
