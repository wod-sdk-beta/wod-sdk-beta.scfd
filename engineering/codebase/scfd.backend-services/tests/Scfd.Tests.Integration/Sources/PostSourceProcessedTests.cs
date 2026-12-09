using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Ai.Testing.Providers;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The processed read over a real tagging pass: the answer's provider, model and prompt version come from its
/// row, its cost and latency from the AI module's inference log.</summary>
public sealed class PostSourceProcessedTests
{
    [Fact]
    public async Task QueryPostSourceProcessed_ShouldPriceEachAnswerFromTheInferenceLog()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdPostSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(
            domains: [new { node = "style-fashion/womens-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var untagged = await host.SaveAsync("later", "A later post", "Queued, not tagged yet.");

        var overview = host.Scoped.GetRequiredService<IPostSourceOverviewBroker>();
        var page = PostHost.Value(await overview.QueryPostSourceProcessedAsync(host.PostSourceId, new PostSourceProcessedQuery()));

        page.Items.Select(post => post.PostId).Should().Contain(saved.Post.Id).And.NotContain(untagged.Post.Id);
        var tags = page.Items.Single(post => post.PostId == saved.Post.Id).Tags;
        tags.Should().Match<ProcessedTagsModel>(value => value.Status == ExtractionStatus.Done && value.IsCurrent && value.SubjectType == PostSubjectType.Event
            && value.TitleEn == "Tashkent Fashion Week");
        tags.Domains.Should().ContainSingle().Which.Should().Be(new ProcessedDomainModel("style-fashion/womens-fashion", "Women's Fashion", true));
        tags.Answer.Should().Match<ProcessedAnswerModel>(answer => answer.Provider == "anthropic" && answer.Model == "claude-haiku-5-5"
            && answer.PromptVersion == 1 && answer.LatencyMs == 50 && answer.CostMicroUsd != null
            && answer.InputTokens == 100 && answer.OutputTokens == 20);
    }

    [Fact]
    public async Task QueryPostSourceProcessed_ShouldCarryThePostFields_AndCountOnlySuccessfulTags()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdPostSources());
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
        PostHost.Value(await host.Posts.MergeAsync(saved.Post.Id, duplicate.Post.Id));

        var overview = host.Scoped.GetRequiredService<IPostSourceOverviewBroker>();
        var page = PostHost.Value(await overview.QueryPostSourceProcessedAsync(host.PostSourceId, new PostSourceProcessedQuery()));

        page.Items.Should().ContainSingle().Which.Should().Match<PostSourceProcessedPostModel>(post => post.PostId == saved.Post.Id
            && post.Type == PostType.Event && post.Status == PostStatus.Live && post.Language == "en" && post.PipelineId == null);

        var source = PostHost.Value(await overview.ListOverviewAsync()).Single(row => row.PostSourceId == host.PostSourceId);

        source.ProcessedCount.Should().Be(page.Total).And.Be(1);
        source.PostCount.Should().Be(3);
        (await overview.GetPostSourceProcessedPostAsync(host.PostSourceId, failed.Post.Id))
            .Should().BeOfType<Result<PostSourceProcessedPostDetailsModel>.Failure>();
    }

    [Fact]
    public async Task GetPostSourceProcessedPost_ShouldNameTheInferenceEachPassRanAs_AndPriceItFromTheLog()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdPostSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(
            domains: [new { node = "style-fashion/womens-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var untagged = await host.SaveAsync("later", "A later post", "Queued, not tagged yet.");

        var overview = host.Scoped.GetRequiredService<IPostSourceOverviewBroker>();
        var details = PostHost.Value(await overview.GetPostSourceProcessedPostAsync(host.PostSourceId, saved.Post.Id));

        details.Post.PostId.Should().Be(saved.Post.Id);
        details.Evidence.Should().BeEmpty("no extraction ran");
        var pass = details.Passes.Should().ContainSingle().Subject;
        pass.Should().Match<ProcessedPassModel>(value => value.PassType == ProcessingPassType.PostTags && value.Status == ExtractionStatus.Done && value.InferenceId != null
            && value.Answer.LatencyMs == 50 && value.Answer.InputTokens == 100 && value.Answer.OutputTokens == 20);
        pass.Attempts.Should().ContainSingle().Which.Should().Match<ProcessedAttemptModel>(attempt => attempt.Id == pass.InferenceId
            && attempt.Outcome == AiOutcome.Succeeded && attempt.LatencyMs == 50 && attempt.Provider == "anthropic");
        (await overview.GetPostSourceProcessedPostAsync(host.PostSourceId, untagged.Post.Id)).Should().BeOfType<Result<PostSourceProcessedPostDetailsModel>.Failure>();
    }

    [Fact]
    public async Task GetPostSourceProcessedPost_ShouldListTheFailedAttemptsBeforeTheFinalOne()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.AddScfdPostSources());
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(16));
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var overview = host.Scoped.GetRequiredService<IPostSourceOverviewBroker>();
        var pass = PostHost.Value(await overview.GetPostSourceProcessedPostAsync(host.PostSourceId, saved.Post.Id)).Passes.Single();

        pass.Attempts.Select(attempt => attempt.Outcome).Should().Equal(AiOutcome.Failed, AiOutcome.Succeeded);
        pass.Attempts[0].ErrorKind.Should().Be(AiErrorKind.RateLimited);
        pass.Attempts[^1].Id.Should().Be(pass.InferenceId!.Value);
        pass.Attempts[0].AtUtc.Should().BeBefore(pass.Attempts[^1].AtUtc);
    }
}
