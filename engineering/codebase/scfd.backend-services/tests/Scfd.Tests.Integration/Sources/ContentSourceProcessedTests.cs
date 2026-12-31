using AwesomeAssertions;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The processed read over a real tagging pass: the row, plus cost and latency from the log.</summary>
public sealed class ContentSourceProcessedTests
{
    [Fact]
    public async Task QueryContentSourceProcessed_ShouldPriceEachAnswerFromTheInferenceLog()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdContentSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(
            domains: [new { node = "style-fashion/womens-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var untagged = await host.SaveAsync("later", "A later post", "Queued, not tagged yet.");

        var overview = host.Scoped.GetRequiredService<IContentSourceOverviewBroker>();
        var page = (await overview.QueryContentSourceProcessedAsync(host.ContentSourceId, new ContentSourceProcessedQuery())).ValueOrThrow();

        page.Items.Select(post => post.PostId).Should().Contain(saved.Post.Id).And.NotContain(untagged.Post.Id);
        var tags = page.Items.Single(post => post.PostId == saved.Post.Id).Tags;
        tags.Should().Match<ProcessedTagsModel>(value => value.Status == ExtractionStatus.Done && value.IsCurrent && value.SubjectType == PostSubjectType.Event
            && value.TitleEn == "Tashkent Fashion Week");
        tags.Domains.Should().ContainSingle().Which.Should().Be(new ProcessedDomainModel("style-fashion/womens-fashion",
            ScfdLocalizedText.Of("Women's Fashion", ru: "Женская мода", uz: "Ayollar modasi"), true));
        tags.Answer.Should().Match<ProcessedAnswerModel>(answer => answer.Provider == "anthropic" && answer.Model == "claude-haiku-5-5"
            && answer.PromptVersion == 1 && answer.LatencyMs == 50 && answer.CostMicroUsd != null
            && answer.InputTokens == 100 && answer.OutputTokens == 20);
    }

    [Fact]
    public async Task QueryContentSourceProcessed_ShouldCarryThePostFields_AndCountOnlySuccessfulTags()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdContentSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        var duplicate = await host.SaveAsync("dup", "Tashkent Fashion Week again", "Moda haftaligi yana dekabrda.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(2);

        var failed = await host.SaveAsync("failed", "A fair", "The classifier will fail on this post.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_tags WHERE post_id=@post", ("post", failed.Post.Id)))
            .Should().Be("failed");

        await host.SaveAsync("later", "A later post", "Queued, not tagged yet.");
        (await host.Posts.MergeAsync(saved.Post.Id, duplicate.Post.Id)).ValueOrThrow();

        var overview = host.Scoped.GetRequiredService<IContentSourceOverviewBroker>();
        var page = (await overview.QueryContentSourceProcessedAsync(host.ContentSourceId, new ContentSourceProcessedQuery())).ValueOrThrow();

        page.Items.Should().ContainSingle().Which.Should().Match<ContentSourceProcessedPostModel>(post => post.PostId == saved.Post.Id
            && post.Type == PostType.Event && post.Status == PostStatus.Live && post.Language == "en" && post.PipelineId == null);

        var source = (await overview.GetAllOverviewsAsync()).ValueOrThrow().Single(row => row.ContentSourceId == host.ContentSourceId);

        source.ProcessedCount.Should().Be(page.Total).And.Be(1);
        source.PostCount.Should().Be(3);
        (await overview.GetContentSourceProcessedPostAsync(host.ContentSourceId, failed.Post.Id))
            .Should().BeOfType<Result<ContentSourceProcessedPostDetailsModel>.Failure>();
    }

    [Fact]
    public async Task GetContentSourceProcessedPost_ShouldNameTheInferenceEachPassRanAs_AndPriceItFromTheLog()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdContentSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(
            domains: [new { node = "style-fashion/womens-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var untagged = await host.SaveAsync("later", "A later post", "Queued, not tagged yet.");

        var overview = host.Scoped.GetRequiredService<IContentSourceOverviewBroker>();
        var details = (await overview.GetContentSourceProcessedPostAsync(host.ContentSourceId, saved.Post.Id)).ValueOrThrow();

        details.Post.PostId.Should().Be(saved.Post.Id);
        details.Evidence.Should().BeEmpty("no extraction ran");
        var pass = details.Passes.Should().ContainSingle().Subject;
        pass.Should().Match<ProcessedPassModel>(value => value.PassType == ProcessingPassType.PostTags && value.Status == ExtractionStatus.Done && value.InferenceId != null
            && value.Answer.LatencyMs == 50 && value.Answer.InputTokens == 100 && value.Answer.OutputTokens == 20);
        pass.Attempts.Should().ContainSingle().Which.Should().Match<ProcessedAttemptModel>(attempt => attempt.Id == pass.InferenceId
            && attempt.Outcome == AiOutcome.Succeeded && attempt.LatencyMs == 50 && attempt.Provider == "anthropic");
        (await overview.GetContentSourceProcessedPostAsync(host.ContentSourceId, untagged.Post.Id)).Should().BeOfType<Result<ContentSourceProcessedPostDetailsModel>.Failure>();
    }

    [Fact]
    public async Task GetContentSourceProcessedPost_ShouldListTheFailedAttemptsBeforeTheFinalOne()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdContentSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(16));
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var overview = host.Scoped.GetRequiredService<IContentSourceOverviewBroker>();
        var pass = (await overview.GetContentSourceProcessedPostAsync(host.ContentSourceId, saved.Post.Id)).ValueOrThrow().Passes.Single();

        pass.Attempts.Select(attempt => attempt.Outcome).Should().Equal(AiOutcome.Failed, AiOutcome.Succeeded);
        pass.Attempts[0].ErrorKind.Should().Be(AiErrorKind.RateLimited);
        pass.Attempts[^1].Id.Should().Be(pass.InferenceId!.Value);
        pass.Attempts[0].AtUtc.Should().BeBefore(pass.Attempts[^1].AtUtc);
    }

    [Fact]
    public async Task GetContentSourceProcessedPost_ShouldSayThePassWasGivenUp_AfterTwelveFailures()
    {
        await using var host = await PostExtractionTests.StartAsync(true, services => services.AddScfdContentSources(),
            PostExtractionTests.Want("event", "style-fashion"));
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.BadRequest);
        var overview = host.Scoped.GetRequiredService<IContentSourceOverviewBroker>();

        async Task<ContentSourceProcessedPostDetailsModel> FailAsync(int times)
        {
            for (var day = 0; day < times; day++)
            {
                await PostExtractionTests.Extraction(host).ProcessDueAsync();
                host.Clock.Advance(TimeSpan.FromDays(1.1));
            }

            return (await overview.GetContentSourceProcessedPostAsync(host.ContentSourceId, saved.Post.Id)).ValueOrThrow();
        }

        var eleventh = await FailAsync(11);
        var twelfth = await FailAsync(1);

        eleventh.Passes[^1].Should().Match<ProcessedPassModel>(pass => pass.PassType == ProcessingPassType.ExtractEvent
            && !pass.IsParked && pass.FailureCount == 11);
        twelfth.Passes[^1].Should().Match<ProcessedPassModel>(pass => pass.IsParked && pass.FailureCount == 12
            && pass.ErrorType == AiFailureReasonType.BadRequest);
        twelfth.Post.Extraction.Should().Match<ProcessedExtractionModel>(extraction => extraction.IsParked && extraction.FailureCount == 12);
        twelfth.Passes[0].Should().Match<ProcessedPassModel>(pass => !pass.IsParked && pass.FailureCount == 0);
        var listed = (await overview.QueryContentSourceProcessedAsync(host.ContentSourceId, new ContentSourceProcessedQuery())).ValueOrThrow();
        listed.Items.Should().ContainSingle().Which.Extraction!.IsParked.Should().BeTrue();

        // A new text is tagged again; while that keeps failing, the old answer stays and says its pass was given up.
        await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi yanvarda bo'ladi.");
        for (var day = 0; day < 12; day++)
        {
            await host.Tags.ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }

        var stale = (await overview.GetContentSourceProcessedPostAsync(host.ContentSourceId, saved.Post.Id)).ValueOrThrow().Post.Tags;
        stale.Should().Match<ProcessedTagsModel>(tags => tags.Status == ExtractionStatus.Done && !tags.IsCurrent
            && tags.IsParked && tags.FailureCount == 12);
    }
}
