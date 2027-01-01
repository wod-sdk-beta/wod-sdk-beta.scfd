using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Integration.Catalog;

/// <summary>An extraction answer and a selector adoption write no event for a post whose every link is off.</summary>
[Collection("Post delivery transactions")]
public sealed class ContentSourceCatalogExtractedAndAdoptTests
{
    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion", "topic:fashion-week"];
    private static readonly string[] SportsTags = ["type:event", "domain:sports", "topic:marathon"];
    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] };

    [Fact]
    public async Task Extracted_ShouldWriteNoEventForAnOffContentSource_ToAChannelOrASelectorSubscription_AndWriteAgainWhenItsEntryIsOn()
    {
        await using var host = await PostHost.StartAsync();
        var channel = (await host.Delivery.SubscribeAsync(Channel(host))).ValueOrThrow();
        var selector = (await host.Delivery.SubscribeAsync(Selector(host, "ocharo-events"))).ValueOrThrow();
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, "fw", "A fashion week."), Tagged("Fashion week", "A fashion week.", FashionTags))).ValueOrThrow();

        (await host.PullUntilAsync(channel.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle();
        (await host.PullUntilAsync(selector.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle();

        await CatalogSql.TurnOffAsync(host.ConnectionString, host.ContentSourceId);

        await ExtractedAsync(host, saved.Post.Id, ":x1");

        (await host.Delivery.PullAsync(channel.Id)).ValueOrThrow().Data.Should().ContainSingle("an answer for an off source's post writes no event to a channel");
        (await host.Delivery.PullAsync(selector.Id)).ValueOrThrow().Data.Should().ContainSingle("nor to a selector subscription");

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);
        await ExtractedAsync(host, saved.Post.Id, ":x2");

        foreach (var id in new[] { channel.Id, selector.Id })
        {
            var page = await host.PullUntilAsync(id, page => page.Data.Count >= 2);

            page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted);
        }
    }

    [Fact]
    public async Task Adopt_ShouldWriteNoEventForAnOffContentSource_NeitherANewNorAnUnmatch_AndWriteWhenItsEntryIsOn()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var old = (await scope.Delivery.SubscribeAsync(Channel(host))).ValueOrThrow();
        (await scope.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, "fw", "A fashion week."), Tagged("Fashion week", "A fashion week.", FashionTags))).ValueOrThrow();
        (await scope.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, "run", "A marathon."), Tagged("A marathon", "A marathon.", SportsTags))).ValueOrThrow();
        var into = (await scope.Delivery.SubscribeAsync(Selector(host, "adopting") with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();

        (await host.PullUntilAsync(old.Id, page => page.Data.Count >= 2)).Data.Should().HaveCount(2, "the channel holds both posts");

        await CatalogSql.TurnOffAsync(host.ConnectionString, host.ContentSourceId);
        var request = new SelectorAdoptRequest { IntoSubscriptionId = into.Id, FromSubscriptionIds = [old.Id] };

        var off = (await scope.Operations.AdoptAsync(request)).ValueOrThrow();

        (off.Considered, off.New, off.Unmatched).Should().Be((2, 0, 0), "adopting writes neither a new nor an unmatch for an off source's post");
        (await Events(host, into.Id)).Should().Be(0);

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);
        var on = (await scope.Operations.AdoptAsync(request)).ValueOrThrow();

        (on.New, on.Unmatched).Should().Be((1, 1), "with the entry on, the fashion week is adopted and the marathon is unmatched as before");
        (await Events(host, into.Id)).Should().Be(2);
    }

    /// <summary>Appends an extraction answer in its own transaction, as the extraction lane does.</summary>
    internal static async Task ExtractedAsync(
        PostHost host,
        Guid postId,
        string suffix)
    {
        var post = (await host.Posts.GetPostAsync(postId)).ValueOrThrow();
        using var extras = JsonDocument.Parse("""{"price":"50 000"}""");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await DeliveryEventWriter.AppendExtractedAsync(connection, transaction, post, "extraction", extras.RootElement.Clone(), suffix,
            host.Clock.GetUtcNow().AddMinutes(1), new DeliveryPostFilters([], NullLogger.Instance, new UtcClock(host.Clock)), CancellationToken.None);
        await transaction.CommitAsync();
    }

    private static Task<long> Events(PostHost host, Guid subscriptionId)
    {
        return host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscriptionId));
    }

    private static SubscriptionDeclaration Channel(PostHost host)
    {
        return new()
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, Schema = "wod.event.v1", BackfillModeType = BackfillModeType.None,
        };
    }

    private static SubscriptionDeclaration Selector(PostHost host, string name)
    {
        return new()
        {
            TenantId = host.TenantId, Name = name, Selector = Fashion,
        };
    }

    private static PostEnvelope Tagged(
        string title,
        string text,
        string[] tags)
    {
        return PostStoreTests.Envelope(title, text) with
        {
            Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
        };
    }

    /// <summary>Opens the module again over the host's database with the subscription operations broker.</summary>
    internal static OperationsScope Open(PostHost host)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery().AddScfdSubscriptionOperations();
        var provider = services.BuildServiceProvider(validateScopes: true);
        return new OperationsScope(provider, provider.CreateAsyncScope());
    }

    internal sealed class OperationsScope(ServiceProvider provider, AsyncServiceScope scope) : IAsyncDisposable
    {
        internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
        internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        internal ISubscriptionOperationsBroker Operations => scope.ServiceProvider.GetRequiredService<ISubscriptionOperationsBroker>();

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
        }
    }
}
