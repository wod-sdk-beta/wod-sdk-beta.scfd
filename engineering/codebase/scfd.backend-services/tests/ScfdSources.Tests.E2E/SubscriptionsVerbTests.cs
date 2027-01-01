using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdSources.Tests.E2E;

/// <summary>The <c>subscriptions</c> host verb: Ocharo's cutover to a selector subscription.</summary>
public sealed class SubscriptionsVerbTests
{
    private const string FilterKey = OcharoFashionFilter.FilterKey;

    private static readonly string[] WeekTags = ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion", "topic:fashion-week"];
    private static readonly string[] BeautyTags = ["type:event", "domain:style-fashion", "domain:style-fashion/beauty", "topic:cosmetics", "topic:skin-care"];
    private static readonly string[] ShowTags = ["type:event", "domain:style-fashion", "domain:style-fashion/beauty", "topic:cosmetics", "topic:fashion-show"];
    private static readonly string[] TradeTags =
    [
        "type:event", "domain:business-and-finance/industries/apparel-industry", "domain:business-and-finance/industries", "domain:business-and-finance", "topic:textile",
    ];
    private static readonly string[] BuildTags = ["type:event", "domain:business-and-finance", "topic:building-materials"];
    private static readonly string[] SportsTags = ["type:event", "domain:sports", "topic:marathon"];

    [Fact]
    public async Task List_ShouldPrintTheTenantsSubscriptions()
    {
        await using var world = await World.StartAsync();
        var selector = await world.SelectorAsync();
        var channel = await world.ChannelAsync();
        var other = await world.OtherTenantSelectorAsync();

        var owned = await world.RunAsync("list", "--tenant", "ocharo");

        owned.Exit.Should().Be(0, owned.Error);
        owned.Error.Should().Contain($"{selector.Id:D} selector ocharo-events selector v1 active 0 waiting, never read")
            .And.Contain($"{channel.Id:D} channel - {FilterKey} active 0 waiting, never read")
            .And.NotContain(other.Id.ToString("D"));
        var rows = Last(owned.Output).GetProperty("subscriptions").EnumerateArray().ToArray();
        rows.Select(row => row.GetProperty("id").GetGuid()).Should().BeEquivalentTo([selector.Id, channel.Id]);
        var selectorRow = rows.Single(row => row.GetProperty("id").GetGuid() == selector.Id);
        selectorRow.GetProperty("tenant").GetString().Should().Be("ocharo");
        selectorRow.GetProperty("type").GetString().Should().Be("selector");
        selectorRow.GetProperty("name").GetString().Should().Be("ocharo-events");
        selectorRow.GetProperty("selectorVersion").GetInt32().Should().Be(1);
        selectorRow.GetProperty("status").GetString().Should().Be("active");
        selectorRow.GetProperty("pending").GetInt32().Should().Be(0);
        rows.Single(row => row.GetProperty("id").GetGuid() == channel.Id).GetProperty("filterKey").GetString().Should().Be(FilterKey);

        var everyone = await world.RunAsync("list");

        everyone.Exit.Should().Be(0, everyone.Error);
        Last(everyone.Output).GetProperty("subscriptions").GetArrayLength().Should().Be(3);
        everyone.Error.Should().EndWith(Lines("3 subscription(s)"));
        var nobody = await world.RunAsync("list", "--tenant", "nobody");
        (nobody.Exit, nobody.Output, nobody.Error).Should().Be((1, "", Lines("subscriptions list: No tenant 'nobody'.")));
    }

    [Fact]
    public async Task Show_ShouldResolveAnIdOrAName_AndRefuseAnAmbiguousOne()
    {
        await using var world = await World.StartAsync();
        var selector = await world.SelectorAsync();
        var other = await world.OtherTenantSelectorAsync();

        var byName = await world.RunAsync("show", "--subscription", "ocharo-events", "--tenant", "ocharo");
        var byId = await world.RunAsync("show", "--subscription", other.Id.ToString("D"));
        var ambiguous = await world.RunAsync("show", "--subscription", "ocharo-events");

        byName.Exit.Should().Be(0, byName.Error);
        var shown = Last(byName.Output);
        shown.GetProperty("tenant").GetString().Should().Be("ocharo");
        shown.GetProperty("subscription").GetProperty("id").GetGuid().Should().Be(selector.Id);
        shown.GetProperty("subscription").GetProperty("selector").GetProperty("subjectTypes").EnumerateArray().Select(item => item.GetString()).Should().Equal("event");
        byId.Exit.Should().Be(0, byId.Error);
        Last(byId.Output).GetProperty("tenant").GetString().Should().Be("other");
        ambiguous.Exit.Should().Be(1);
        ambiguous.Output.Should().BeEmpty();
        byName.Error.Should().Be(Lines($"{selector.Id:D} selector ocharo-events selector v1 active 0 waiting, never read"));
        ambiguous.Error.Should().MatchRegex("^subscriptions show: 'ocharo-events' names 2 subscriptions \\(("
            + $"{selector.Id:D}, {other.Id:D}|{other.Id:D}, {selector.Id:D})\\); name one by its id or add --tenant\\.\r?\n$");
        (await world.RunAsync("show", "--subscription", "ocharo-events", "--tenant", "other")).Exit.Should().Be(0);
        var foreign = await world.RunAsync("show", "--subscription", selector.Id.ToString("D"), "--tenant", "other");
        (foreign.Exit, foreign.Error).Should().Be((1, Lines($"subscriptions show: Subscription {selector.Id:D} belongs to another tenant than 'other'.")),
            "the id belongs to another tenant");
        var unnamed = await world.RunAsync("show", "--subscription", "no-such-name");
        (unnamed.Exit, unnamed.Error).Should().Be((1, Lines("subscriptions show: No subscription is named 'no-such-name'.")));
        (await world.RunAsync("show", "--subscription", "no-such-name", "--tenant", "ocharo")).Error.Should()
            .Be(Lines("subscriptions show: No subscription is named 'no-such-name' for tenant 'ocharo'."));
    }

    [Fact]
    public async Task Selector_ShouldSetAVersion_AndPrintTheWindowCounts()
    {
        await using var world = await World.StartAsync();
        var subscription = await world.SelectorAsync();
        await world.SeedAsync();

        var stored = await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo");

        stored.Exit.Should().Be(0, stored.Error);
        var current = Last(stored.Output);
        stored.Error.Should().Be(Lines("ocharo-events: selector v1"));
        current.GetProperty("selectorVersion").GetInt32().Should().Be(1);
        current.GetProperty("selector").GetProperty("topics").EnumerateArray().Select(item => item.GetString()).Should().Equal("fashion-show", "textile");

        var changed = world.OcharoLike() with { ExcludeDomains = ["style-fashion/high-fashion"] };
        var sinceDate = DateTime.UtcNow.AddDays(-3).Date;
        string since = sinceDate.ToString("yyyy-MM-dd");
        var set = await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo", "--set", Json(changed), "--since", since, "--by", "dev-check");

        set.Exit.Should().Be(0, set.Error);
        var counts = Last(set.Output);
        counts.GetProperty("subscriptionId").GetGuid().Should().Be(subscription.Id);
        counts.GetProperty("selectorVersion").GetInt32().Should().Be(2);
        counts.GetProperty("isUpdated").GetBoolean().Should().BeTrue();
        counts.GetProperty("windowSinceUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(sinceDate, TimeSpan.Zero).AddHours(-5),
            "a date alone starts at midnight in Tashkent, five hours ahead of UTC");
        (counts.GetProperty("considered").GetInt32(), counts.GetProperty("newMatches").GetInt32(), counts.GetProperty("unmatched").GetInt32(),
            counts.GetProperty("rematched").GetInt32(), counts.GetProperty("pending").GetInt32()).Should().Be((8, 0, 1, 0, 1),
            "the three held posts and every live post in the window are re-judged: the fashion week leaves, the untagged post waits");
        set.Error.Should().Be(Lines($"ocharo-events: selector changed to v2; window since {Minute(counts.GetProperty("windowSinceUtc"))}: "
            + "8 considered, 0 new, 1 unmatched, 0 rematched, 1 pending"));
        (await world.CountAsync("SELECT count(*) FROM scfd.subscription_selectors WHERE subscription_id=@id", subscription.Id)).Should().Be(2);
        (await world.TextAsync("SELECT updated_by FROM scfd.subscription_selectors WHERE subscription_id=@id AND version=2", subscription.Id)).Should().Be("dev-check");
        (await world.CountAsync("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND type='post.unmatched' AND reason='resync'", subscription.Id))
            .Should().Be(1);

        var unknown = await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo", "--set",
            Json(changed with { Domains = [new SelectorDomain { Key = "no-such-node" }] }));

        unknown.Exit.Should().Be(1, "a taxonomy key the module does not know is refused, not a usage error");
        (await world.CountAsync("SELECT selector_version FROM scfd.subscriptions WHERE id=@id", subscription.Id)).Should().Be(2);
    }

    [Fact]
    public async Task Selector_ShouldKeepTheVersion_WhenUnchanged()
    {
        await using var world = await World.StartAsync();
        var subscription = await world.SelectorAsync();
        await world.SeedAsync();
        long events = await world.CountAsync("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", subscription.Id);
        string stored = Last((await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo")).Output).GetProperty("selector").GetRawText();

        var same = await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo", "--set", stored);

        same.Exit.Should().Be(0, same.Error);
        var counts = Last(same.Output);
        counts.GetProperty("selectorVersion").GetInt32().Should().Be(1);
        counts.GetProperty("isUpdated").GetBoolean().Should().BeFalse();
        counts.GetProperty("considered").GetInt32().Should().Be(0);
        same.Error.Should().Be(Lines("ocharo-events: selector unchanged at v1; nothing written"));
        (await world.CountAsync("SELECT count(*) FROM scfd.subscription_selectors WHERE subscription_id=@id", subscription.Id)).Should().Be(1);
        (await world.CountAsync("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", subscription.Id)).Should().Be(events);
    }

    [Fact]
    public async Task State_ShouldArchive_AndRefuseReactivation()
    {
        await using var world = await World.StartAsync();
        var subscription = await world.SelectorAsync();
        var channel = await world.ChannelAsync();

        var suspended = await world.RunAsync("state", "--subscription", "ocharo-events", "--tenant", "ocharo", "--state", "suspended");
        var resumed = await world.RunAsync("state", "--subscription", "ocharo-events", "--tenant", "ocharo", "--state", "ACTIVE");
        var archived = await world.RunAsync("state", "--subscription", "ocharo-events", "--tenant", "ocharo", "--state", "archived");
        var again = await world.RunAsync("state", "--subscription", "ocharo-events", "--tenant", "ocharo", "--state", "archived");
        var reactivated = await world.RunAsync("state", "--subscription", "ocharo-events", "--tenant", "ocharo", "--state", "active");

        Last(suspended.Output).GetProperty("status").GetString().Should().Be("suspended");
        suspended.Error.Should().Be(Lines("ocharo-events: active -> suspended"));
        Last(resumed.Output).GetProperty("status").GetString().Should().Be("active");
        archived.Exit.Should().Be(0, archived.Error);
        Last(archived.Output).GetProperty("status").GetString().Should().Be("archived");
        again.Exit.Should().Be(0, "the same state answers unchanged");
        again.Error.Should().Be(Lines("ocharo-events: already archived"));
        reactivated.Exit.Should().Be(1);
        reactivated.Error.Should().Contain("stays archived");
        reactivated.Output.Should().BeEmpty();
        (await world.TextAsync("SELECT status FROM scfd.subscriptions WHERE id=@id", subscription.Id)).Should().Be("archived");
        (await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo", "--set", Json(world.OcharoLike()))).Exit
            .Should().Be(1, "an archived subscription keeps its selector");

        var retired = await world.RunAsync("state", "--subscription", channel.Id.ToString("D"), "--state", "archived");

        retired.Exit.Should().Be(0, retired.Error);
        Last(retired.Output).GetProperty("type").GetString().Should().Be("channel");
        (await world.RunAsync("list", "--tenant", "ocharo")).Error.Should().Contain($"{channel.Id:D} channel - {FilterKey} archived");
    }

    [Fact]
    public async Task Diff_ShouldCountAndListDisagreements()
    {
        await using var world = await World.StartAsync();
        await world.SelectorAsync();
        var posts = await world.SeedAsync();

        var diff = await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", FilterKey, "--pending");

        diff.Exit.Should().Be(0, diff.Error);
        var result = Last(diff.Output);
        result.GetProperty("subscription").GetString().Should().Be("ocharo-events");
        result.GetProperty("selectorVersion").GetInt32().Should().Be(1);
        result.GetProperty("filterKey").GetString().Should().Be(FilterKey);
        (result.GetProperty("posts").GetInt32(), result.GetProperty("outOfScope").GetInt32(), result.GetProperty("both").GetInt32(),
            result.GetProperty("filterOnly").GetInt32(), result.GetProperty("selectorOnly").GetInt32(), result.GetProperty("neither").GetInt32(),
            result.GetProperty("pending").GetInt32(), result.GetProperty("filterUndecided").GetInt32())
            .Should().Be((8, 1, 2, 2, 1, 1, 1, 0));
        result.GetProperty("unextracted").GetInt32().Should().Be(3, "both and selector only");
        var items = result.GetProperty("items").EnumerateArray().ToArray();
        items.Select(item => item.GetProperty("postId").GetGuid()).Should().Equal([.. InPostOrder(posts.Build, posts.Beauty), posts.Show, posts.Waiting],
            "the filter-only posts come first, then the selector-only one, then the pending one");

        var beauty = items.Single(item => item.GetProperty("postId").GetGuid() == posts.Beauty);
        (beauty.GetProperty("filter").GetString(), beauty.GetProperty("selectorVerdictType").GetString()).Should().Be(("yes", "noMatch"));
        Texts(beauty.GetProperty("clauses")).Should().Equal("except:style-fashion/beauty");
        Texts(beauty.GetProperty("topics")).Should().Equal("cosmetics", "skin-care");
        var show = items.Single(item => item.GetProperty("postId").GetGuid() == posts.Show);
        (show.GetProperty("filter").GetString(), show.GetProperty("selectorVerdictType").GetString()).Should().Be(("no", "match"));
        Texts(show.GetProperty("clauses")).Should().Equal("type:event", "topic:fashion-show");
        show.GetProperty("title").GetString().Should().Be("Beauty expo");
        show.GetProperty("contentSource").GetString().Should().Be("afisha_example_source");
        var build = items.Single(item => item.GetProperty("postId").GetGuid() == posts.Build);
        (build.GetProperty("filter").GetString(), build.GetProperty("selectorVerdictType").GetString()).Should().Be(("yes", "noMatch"));
        Texts(build.GetProperty("clauses")).Should().Equal("no-subject");
        var waiting = items[^1];
        waiting.GetProperty("selectorVerdictType").GetString().Should().Be("pending");
        Texts(waiting.GetProperty("clauses")).Should().Equal("untagged");
        diff.Error.Should().StartWith($"ocharo-events v1 against {FilterKey} since {Minute(result.GetProperty("sinceUtc"))}: "
                + "8 posts, 1 out of scope, 2 both, 2 filter only, 1 selector only, 1 neither, 1 pending, 0 filter undecided" + Environment.NewLine
                + "  3 matched without extraction: no operator asks for their topic or source" + Environment.NewLine)
            .And.Contain(Lines($"  {posts.Beauty:D} filter yes selector noMatch [except:style-fashion/beauty] afisha_example_source"));

        var listed = await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", FilterKey);

        Last(listed.Output).GetProperty("items").GetArrayLength().Should().Be(3, "pending posts are listed only on ask");

        var capped = await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", FilterKey, "--limit", "2");

        Last(capped.Output).GetProperty("items").GetArrayLength().Should().Be(2);
        Last(capped.Output).GetProperty("filterOnly").GetInt32().Should().Be(2);
        Last(capped.Output).GetProperty("selectorOnly").GetInt32().Should().Be(1, "the limit caps the list, never the counts");

        var counts = await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", FilterKey, "--counts-only");

        Last(counts.Output).GetProperty("items").GetArrayLength().Should().Be(0);
        Last(counts.Output).GetProperty("both").GetInt32().Should().Be(2);
        (await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", "no-such-filter-v1")).Exit.Should().Be(1);
        (await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", FilterKey, "--limit", "1001")).Exit.Should().Be(1);
        (await world.RunAsync("diff", "--subscription", "ocharo-events", "--tenant", "ocharo", "--against", FilterKey, "--limit", "0")).Exit.Should().Be(2);
    }

    [Fact]
    public async Task Explain_ShouldPrintTheVerdict()
    {
        await using var world = await World.StartAsync();
        await world.SelectorAsync();
        var posts = await world.SeedAsync();

        var held = await world.RunAsync("explain", "--subscription", "ocharo-events", "--tenant", "ocharo", "--post", posts.Week.ToString("D"));

        held.Exit.Should().Be(0, held.Error);
        var week = Last(held.Output);
        week.GetProperty("verdictType").GetString().Should().Be("match");
        week.GetProperty("heldStatus").GetString().Should().Be("held");
        week.GetProperty("revision").GetInt32().Should().Be(1);
        Texts(week.GetProperty("clauses")).Should().Equal("type:event", "domain:style-fashion");
        week.GetProperty("context").EnumerateObject().ToDictionary(pair => pair.Name, pair => pair.Value.GetString())
            .Should().Equal(new Dictionary<string, string?> { ["catalog"] = "ocharo-fashion", ["defaultKind"] = "exhibition" });
        week.GetProperty("subjectType").GetString().Should().Be("event");
        Texts(week.GetProperty("domains")).Should().Equal("style-fashion/high-fashion");
        Texts(week.GetProperty("topics")).Should().Equal("fashion-week");
        held.Error.Should().Be(Lines($"ocharo-events v1: post {posts.Week:D} revision 1 is match [type:event, domain:style-fashion], log holds held"));

        var beauty = Last((await world.RunAsync("explain", "--subscription", "ocharo-events", "--tenant", "ocharo", "--post", posts.Beauty.ToString("D"))).Output);

        (beauty.GetProperty("verdictType").GetString(), beauty.GetProperty("heldStatus").GetString()).Should().Be(("noMatch", "none"));
        Texts(beauty.GetProperty("clauses")).Should().Equal("except:style-fashion/beauty");

        var show = Last((await world.RunAsync("explain", "--subscription", "ocharo-events", "--tenant", "ocharo", "--post", posts.Show.ToString("D"))).Output);

        (show.GetProperty("verdictType").GetString(), show.GetProperty("heldStatus").GetString()).Should().Be(("match", "held"));
        Texts(show.GetProperty("clauses")).Should().Equal("type:event", "topic:fashion-show");

        var waiting = Last((await world.RunAsync("explain", "--subscription", "ocharo-events", "--tenant", "ocharo", "--post", posts.Waiting.ToString("D"))).Output);

        (waiting.GetProperty("verdictType").GetString(), waiting.GetProperty("heldStatus").GetString()).Should().Be(("pending", "none"));
        Texts(waiting.GetProperty("clauses")).Should().Equal("untagged");

        var dropped = world.OcharoLike() with { ExcludeDomains = ["style-fashion/high-fashion"] };
        (await world.RunAsync("selector", "--subscription", "ocharo-events", "--tenant", "ocharo", "--set", Json(dropped))).Exit.Should().Be(0);

        var unmatched = Last((await world.RunAsync("explain", "--subscription", "ocharo-events", "--tenant", "ocharo", "--post", posts.Week.ToString("D"))).Output);

        (unmatched.GetProperty("verdictType").GetString(), unmatched.GetProperty("heldStatus").GetString(), unmatched.GetProperty("selectorVersion").GetInt32())
            .Should().Be(("noMatch", "unmatched", 2));
        Texts(unmatched.GetProperty("clauses")).Should().Equal("exclude-domain:style-fashion/high-fashion");

        var missing = await world.RunAsync("explain", "--subscription", "ocharo-events", "--tenant", "ocharo", "--post", Guid.NewGuid().ToString("D"));

        missing.Exit.Should().Be(1);
        missing.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task Adopt_ShouldUnmatchOnce()
    {
        await using var world = await World.StartAsync();
        var channel = await world.ChannelAsync();
        var posts = await world.SeedAsync();
        var selector = await world.SelectorAsync(BackfillModeType.None);
        string[] adopt = ["adopt", "--into", "ocharo-events", "--from", channel.Id.ToString("D"), "--tenant", "ocharo"];

        var dry = await world.RunAsync([.. adopt, "--dry-run"]);

        dry.Exit.Should().Be(0, dry.Error);
        AdoptCounts(dry.Output).Should().Be((5, 0, 2, 2, 1, true));
        dry.Error.Should().Be(Lines("ocharo-events adopts from 1 subscription(s) (dry run, nothing written): "
            + "5 considered, 0 already held, 2 unmatched, 2 new, 1 pending"));
        (await world.EventCountAsync(selector.Id)).Should().Be(0, "a dry run rolls back");

        var real = await world.RunAsync(adopt);

        real.Exit.Should().Be(0, real.Error);
        AdoptCounts(real.Output).Should().Be((5, 0, 2, 2, 1, false));
        real.Error.Should().Be(Lines("ocharo-events adopts from 1 subscription(s): 5 considered, 0 already held, 2 unmatched, 2 new, 1 pending"));
        Last(real.Output).GetProperty("into").GetString().Should().Be("ocharo-events");
        (await world.EventCountAsync(selector.Id)).Should().Be(4);
        (await world.CountAsync("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND type='post.unmatched' AND reason='resync'", selector.Id)).Should().Be(2);
        (await world.CountAsync("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND type='post.new' AND reason='backfill'", selector.Id)).Should().Be(2);
        (await world.CountAsync($"SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND type='post.unmatched' AND post_id IN ('{posts.Build}','{posts.Beauty}')",
            selector.Id)).Should().Be(2, "CAEx Build & Co and the beauty expo leave Ocharo's list");

        var second = await world.RunAsync(adopt);

        second.Exit.Should().Be(0, second.Error);
        AdoptCounts(second.Output).Should().Be((5, 4, 0, 0, 1, false), "a second run writes nothing");
        (await world.EventCountAsync(selector.Id)).Should().Be(4);

        (await world.RunAsync("adopt", "--into", "ocharo-events", "--from", Guid.NewGuid().ToString("D"), "--tenant", "ocharo")).Exit.Should().Be(1);
        var into = await world.RunAsync("adopt", "--into", channel.Id.ToString("D"), "--from", selector.Id.ToString("D"));
        (into.Exit, into.Error).Should().Be((1, Lines($"subscriptions adopt: Subscription {channel.Id:D} is a channel subscription, not a selector subscription.")),
            "only a selector subscription adopts");
    }

    [Fact]
    public async Task Preview_ShouldPrintCountsPerClauseAndContentSource_WithScrubbedTitles()
    {
        await using var world = await World.StartAsync();
        await world.SelectorAsync();
        await world.ChannelAsync();
        var posts = await world.SeedAsync();
        await world.SaveAsync("contact", "Fashion fair, write info@example.com or call +998 90 123 45 67 today", "A fair.", WeekTags);
        string since = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-dd");

        var preview = await world.RunAsync("preview", "--subscription", "ocharo-events", "--tenant", "ocharo", "--since", since, "--samples", "5");

        preview.Exit.Should().Be(0, preview.Error);
        var result = Last(preview.Output);
        result.GetProperty("subscription").GetString().Should().Be("ocharo-events");
        (result.GetProperty("considered").GetInt32(), result.GetProperty("tagged").GetInt32(), result.GetProperty("matched").GetInt32(),
            result.GetProperty("noMatch").GetInt32(), result.GetProperty("pending").GetInt32()).Should().Be((9, 8, 4, 4, 1));
        result.GetProperty("unextracted").GetInt32().Should().Be(4, "this host's operator asked for no extraction");
        var clauses = result.GetProperty("clauses").EnumerateArray().ToDictionary(clause => clause.GetProperty("clause").GetString()!);
        clauses["except:style-fashion/beauty"].GetProperty("removes").GetInt32().Should().Be(1, "dropping the beauty exception admits the beauty expo");
        clauses["topic:fashion-show"].GetProperty("adds").GetInt32().Should().Be(1, "the beauty expo with a show passes only on its topic");
        var sources = result.GetProperty("contentSources").EnumerateArray().ToArray();
        var afisha = sources.Should().ContainSingle("a post no source clause admits has no context link, so no source row counts it").Which;
        (afisha.GetProperty("considered").GetInt32(), afisha.GetProperty("matched").GetInt32(), afisha.GetProperty("pending").GetInt32()).Should().Be((8, 4, 1));
        var samples = result.GetProperty("samples").EnumerateArray().ToArray();
        samples.Should().HaveCount(4);
        samples.Select(sample => sample.GetProperty("title").GetString()).Should().Contain("Fashion fair, write … or call … today");
        samples.Select(sample => sample.GetProperty("postId").GetGuid()).Should().Contain([posts.Week, posts.Show, posts.Texworld]);
        result.GetProperty("nearMisses").EnumerateArray().Should().NotBeEmpty();
        preview.Error.Should().Be(Lines(
            $"ocharo-events v1 since {Minute(result.GetProperty("sinceUtc"))}: 9 considered, 8 tagged, 4 matched, 4 no match, 1 pending",
            "  4 matched without extraction: no operator asks for their topic or source",
            "  type adds 0 removes 0",
            "  domain:style-fashion adds 2 removes 0",
            "  domain:business-and-finance/industries/apparel-industry adds 0 removes 0",
            "  topic:fashion-show adds 1 removes 0",
            "  topic:textile adds 0 removes 0",
            "  except:style-fashion/beauty adds 0 removes 1",
            "  source afisha.example: 8 considered, 4 matched, 1 pending"));
        preview.Output.Should().NotContain("info@example.com").And.NotContain("123 45 67");

        (await world.RunAsync("preview", "--subscription", "ocharo-events", "--tenant", "ocharo", "--samples", "0")).Exit.Should().Be(0);
        (await world.RunAsync("preview", "--subscription", "ocharo-events", "--tenant", "ocharo", "--samples", "51")).Exit.Should().Be(1);
        (await world.RunAsync("preview", "--subscription", world.ChannelId.ToString("D"))).Exit.Should().Be(1, "a channel subscription has no selector");
    }

    [Theory]
    [InlineData("show", null)]
    [InlineData("selector --subscription a --by someone", "--since and --by belong to --set.")]
    [InlineData("selector --subscription a --set {bad",
        "--set is not a selector: 'b' is an invalid start of a property name. Expected a '\"'. Path: $ | LineNumber: 0 | BytePositionInLine: 1.")]
    [InlineData("selector --subscription a --set null", "--set is not a selector.")]
    [InlineData("selector --subscription a --set {\"excludeDomain\":[]}", "--set is not a selector: The JSON property 'excludeDomain' could not be mapped "
        + "to any .NET member contained in type 'WoD.Sdk.Beta.Be.Scfd.Delivery.SubscriptionSelector'.")]
    [InlineData("preview --subscription a --since yesterday", "--since is not a date.")]
    [InlineData("diff --subscription a --against f --counts-only --pending", "--counts-only lists no posts, so it excludes --limit and --pending.")]
    public async Task Usage_ShouldPrintTheProblemAboveTheUsageText_WhenOneIsNamed(string commandLine, string? problem)
    {
        const string usage = """
            Usage: subscriptions list [--tenant <slug>]
                   subscriptions show --subscription <id|name> [--tenant <slug>]
                   subscriptions selector --subscription <id|name> [--tenant <slug>] [--set '<selector json>'] [--since <yyyy-mm-dd>] [--by <who>]
                   subscriptions state --subscription <id|name> [--tenant <slug>] --state <active|suspended|archived>
                   subscriptions preview --subscription <id|name> [--tenant <slug>] [--since <date>] [--samples <n>]
                   subscriptions diff --subscription <id|name> [--tenant <slug>] --against <filter key> [--since <date>] [--limit <n>] [--counts-only] [--pending]
                   subscriptions explain --subscription <id|name> [--tenant <slug>] --post <id>
                   subscriptions adopt --into <id|name> --from <id>[,<id>...] [--tenant <slug>] [--dry-run]
            """;
        await using var services = new ServiceCollection().BuildServiceProvider();

        var run = await VerbOutput.CaptureAsync((output, error) =>
            SubscriptionsVerb.RunAsync(services, commandLine.Split(' '), output, error, CancellationToken.None));

        (run.Exit, run.Output).Should().Be((2, ""));
        run.Error.Should().Be(problem is null ? Lines(usage) : Lines("subscriptions: " + problem, usage));
    }

    [Fact]
    public async Task List_ShouldEndInTheGuardsOneLine_WhenTheStoreFails()
    {
        var collection = new ServiceCollection();
        collection.AddSingleton(BrokerStub.Of<IDeliveryBroker>(_ => throw new StoreDown()));
        collection.AddSingleton(BrokerStub.Of<IRegistrationBroker>(method => throw new NotSupportedException(method)));
        await using var services = collection.BuildServiceProvider();

        var run = await VerbOutput.CaptureAsync((output, error) => ServiceVerbGuard.GuardAsync(SubscriptionsVerb.Name,
            ct => SubscriptionsVerb.RunAsync(services, ["list"], output, error, ct), error, CancellationToken.None));

        (run.Exit, run.Output, run.Error).Should().Be((1, "",
            Lines("subscriptions: the store failed (StoreDown); check the database connection and run `migrate check`.")));
    }

    [Fact]
    public async Task Show_ShouldWarnAboveTheResultLine_WhenItIsLongerThanSixteenKibibytes()
    {
        await using var world = await World.StartAsync();
        await using (var scope = world.Host.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = world.Tenant.Id, Name = "long", Selector = world.OcharoLike(),
                Context = Enumerable.Range(0, 5).ToDictionary(index => $"note{index}", _ => new string('x', 4000)),
            })).ValueOrThrow();

        var shown = await world.RunAsync("show", "--subscription", "long");

        shown.Exit.Should().Be(0, shown.Error);
        int bytes = Encoding.UTF8.GetByteCount(shown.Output.TrimEnd());
        bytes.Should().BeGreaterThan(16 * 1024);
        shown.Error.Should().EndWith(Lines($"The result line is {bytes} bytes; Wheelhouse keeps a last line whole only up to 16 KiB. Lower --limit or --samples."));
    }

    [Fact]
    public async Task List_ShouldPrintDashes_WhenASubscriptionHasNoNameAndNoFilterKey()
    {
        var tag = Stored(SubscriptionType.Tag) with
        {
            Pending = DeliveryConstants.MaxPendingCount, HasMorePending = true, LastReadAtUtc = new DateTimeOffset(2026, 11, 20, 8, 30, 0, TimeSpan.Zero),
        };
        IReadOnlyList<SubscriptionModel> all = [tag];
        await using var services = Stubbed(_ => Task.FromResult(Result<IReadOnlyList<SubscriptionModel>>.Ok(all)));

        var run = await RunAsync(services, "list");

        run.Error.Should().Be(Lines($"{tag.Id:D} tag - - active at least 1000 waiting, read 2026-11-20T08:30Z", "1 subscription(s)"));
    }

    [Fact]
    public async Task Selector_ShouldPrintADashForTheWindow_WhenTheUpdateNamesNone()
    {
        var stored = Stored(SubscriptionType.Selector);
        var update = new SelectorUpdateModel { Subscription = stored with { SelectorVersion = 2 }, IsUpdated = true };
        await using var services = Stubbed(method => method == "GetSubscriptionAsync"
            ? Task.FromResult(Result<SubscriptionModel>.Ok(stored))
            : Task.FromResult(Result<SelectorUpdateModel>.Ok(update)));

        var run = await RunAsync(services, "selector", "--subscription", stored.Id.ToString("D"), "--set", "{}");

        run.Error.Should().Be(Lines($"{stored.Id:D}: selector changed to v2; window since -: 0 considered, 0 new, 0 unmatched, 0 rematched, 0 pending"));
    }

    [Fact]
    public async Task Preview_ShouldMarkATruncatedRunAndNameAnUnnamedSourceById_WhenTheBrokerSaysSo()
    {
        var stored = Stored(SubscriptionType.Selector);
        var sourceId = Guid.NewGuid();
        var model = new SubscriptionPreviewModel
        {
            SinceUtc = new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.Zero), IsTruncated = true,
            ContentSources = [new PreviewContentSourceCount { ContentSourceId = sourceId }],
        };
        var preview = BrokerStub.Of<ISubscriptionPreviewBroker>(_ => Task.FromResult(Result<SubscriptionPreviewModel>.Ok(model)));
        await using var services = Stubbed(_ => Task.FromResult(Result<SubscriptionModel>.Ok(stored)), preview);

        var run = await RunAsync(services, "preview", "--subscription", stored.Id.ToString("D"));

        run.Error.Should().Be(Lines(
            $"{stored.Id:D} v1 since 2001-02-03T04:05Z: 0 considered, 0 tagged, 0 matched, 0 no match, 0 pending (truncated)",
            $"  source {sourceId:D}: 0 considered, 0 matched, 0 pending"));
    }

    private static SubscriptionModel Stored(SubscriptionType type)
    {
        return new()
        {
            Id = Guid.NewGuid(), TenantId = Guid.NewGuid(), Type = type, ModeType = default, Status = SubscriptionStatus.Active, CreatedAtUtc = default,
            SelectorVersion = type == SubscriptionType.Selector ? 1 : null, Selector = type == SubscriptionType.Selector ? new SubscriptionSelector() : null,
        };
    }

    /// <summary>Gives the verb a stubbed delivery broker over a store with no tenant.</summary>
    private static ServiceProvider Stubbed(Func<string, object?> delivery, ISubscriptionPreviewBroker? preview = null)
    {
        IReadOnlyList<TenantModel> none = [];
        var collection = new ServiceCollection();
        collection.AddSingleton(BrokerStub.Of<IDeliveryBroker>(delivery));
        collection.AddSingleton(BrokerStub.Of<IRegistrationBroker>(_ => Task.FromResult(Result<IReadOnlyList<TenantModel>>.Ok(none))));
        if (preview is not null)
            collection.AddSingleton(preview);

        return collection.BuildServiceProvider();
    }

    private static Task<(int Exit, string Output, string Error)> RunAsync(IServiceProvider services, params string[] arguments)
    {
        return VerbOutput.CaptureAsync((output, error) => SubscriptionsVerb.RunAsync(services, arguments, output, error, CancellationToken.None));
    }

    [Theory]
    [InlineData("subscriptions")]
    [InlineData("subscriptions unknown")]
    [InlineData("subscriptions list --force")]
    [InlineData("subscriptions list --tenant")]
    [InlineData("subscriptions show")]
    [InlineData("subscriptions show --subscription")]
    [InlineData("subscriptions show --subscription a --subscription b")]
    [InlineData("subscriptions selector --subscription a --by someone")]
    [InlineData("subscriptions selector --subscription a --set {bad")]
    [InlineData("subscriptions selector --subscription a --set {\"excludeDomain\":[]}")]
    [InlineData("subscriptions selector --subscription a --set {} --since yesterday")]
    [InlineData("subscriptions state --subscription a")]
    [InlineData("subscriptions state --subscription a --state paused")]
    [InlineData("subscriptions preview --subscription a --samples many")]
    [InlineData("subscriptions diff --subscription a")]
    [InlineData("subscriptions diff --subscription a --against f --limit 0")]
    [InlineData("subscriptions diff --subscription a --against f --counts-only --pending")]
    [InlineData("subscriptions diff --subscription a --against f --counts-only --limit 5")]
    [InlineData("subscriptions diff --subscription a --against f --pending --pending")]
    [InlineData("subscriptions explain --subscription a")]
    [InlineData("subscriptions explain --subscription a --post nope")]
    [InlineData("subscriptions adopt --into a")]
    [InlineData("subscriptions adopt --from 3f2c8a0e-6d1b-4b8e-9d57-0a1b2c3d4e5f")]
    [InlineData("subscriptions adopt --into a --from nope")]
    public async Task Usage_ShouldExitTwo(string commandLine)
    {
        string[] args = commandLine.Split(' ');
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ServiceHost.RunAsync(args,
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new InvalidOperationException("A verb must not start the source host."),
            verbs => verbs.AddHostVerb(SubscriptionsVerb.Name, (services, verb, ct) =>
                SubscriptionsVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)),
            output, error, CancellationToken.None);

        exit.Should().Be(2, error.ToString());
        error.ToString().Should().Contain("Usage: subscriptions list");
        output.ToString().Should().BeEmpty();
    }

    private static JsonElement Last(string output)
    {
        return JsonDocument.Parse(output.TrimEnd().Split('\n')[^1]).RootElement;
    }

    private static string Lines(params string[] lines)
    {
        return string.Concat(lines.Select(line => line + Environment.NewLine));
    }

    private static string Minute(JsonElement at)
    {
        return at.GetDateTimeOffset().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }

    private sealed class StoreDown : System.Data.Common.DbException;

    private static string[] Texts(JsonElement array)
    {
        return [.. array.EnumerateArray().Select(item => item.GetString()!)];
    }

    private static string Json(SubscriptionSelector selector)
    {
        return JsonSerializer.Serialize(selector, JsonOptionsConstants.Default);
    }

    private static Guid[] InPostOrder(params Guid[] ids)
    {
        return [.. ids.OrderBy(id => id.ToString("N"), StringComparer.Ordinal)];
    }

    private static (int Considered, int AlreadyHeld, int Unmatched, int New, int Pending, bool IsDryRun) AdoptCounts(string output)
    {
        var result = Last(output);
        return (result.GetProperty("considered").GetInt32(), result.GetProperty("alreadyHeld").GetInt32(), result.GetProperty("unmatched").GetInt32(),
            result.GetProperty("new").GetInt32(), result.GetProperty("pending").GetInt32(), result.GetProperty("isDryRun").GetBoolean());
    }

    /// <summary>The posts every case shares: Ocharo's selector in miniature, against the rules filter.</summary>
    private sealed record Seeded(
        Guid Week,
        Guid Build,
        Guid Beauty,
        Guid Show,
        Guid Texworld,
        Guid Marathon,
        Guid Waiting,
        Guid Outside);

    private sealed class World : IAsyncDisposable
    {
        private readonly Guid _contentSourceId;
        private readonly Guid _secondContentSourceId;
        private readonly Guid _pipelineId;
        private Guid? _channelId;

        private World(
            WebApplication host,
            string connectionString,
            TenantModel tenant,
            Guid contentPublisherId,
            Guid contentSourceId,
            Guid secondContentSourceId,
            Guid pipelineId)
        {
            Host = host;
            ConnectionString = connectionString;
            Tenant = tenant;
            ContentPublisherId = contentPublisherId;
            _contentSourceId = contentSourceId;
            _secondContentSourceId = secondContentSourceId;
            _pipelineId = pipelineId;
        }

        internal WebApplication Host { get; }
        internal string ConnectionString { get; }
        internal TenantModel Tenant { get; }
        internal Guid ContentPublisherId { get; }
        internal Guid ChannelId => _channelId ?? throw new InvalidOperationException("No channel subscription was made.");

        internal static async Task<World> StartAsync()
        {
            var database = await ContentSourcePostgres.NewDatabaseAsync();
            var builder = TestHostBuilder.Compose(new() { ["DatabaseSettings:ConnectionString"] = database });
            var host = builder.BuildOwning(database);
            await host.ConfigureAsync();

            await using var scope = host.Services.CreateAsyncScope();
            var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
            var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "ocharo", Name = "Ocharo" })).ValueOrThrow();
            var publisher = (await registry.Declarer().DeclareContentPublisherAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey("afisha"), Name = "Afisha", Description = "Event listings." })).ValueOrThrow();

            async Task<ContentSourceModel> ContentSourceAsync(string handle, OrganizationKey? publisherKey = null)
            {
                return (await registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
                {
                    Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = publisherKey ?? await registry.Declarer().PublisherKeyAsync(handle) },
                })).ValueOrThrow();
            }

            var source = await ContentSourceAsync("afisha.example", new OrganizationKey(publisher.Key));
            var second = await ContentSourceAsync("second.example");
            var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source.Id })).ValueOrThrow();

            return new World(host, database, tenant, publisher.Id, source.Id, second.Id, pipeline.Id);
        }

        /// <summary>Ocharo's selector in miniature, over the Afisha publisher with its events' context.</summary>
        internal SubscriptionSelector OcharoLike()
        {
            return new()
            {
                SubjectTypes = [SubjectType.Event],
                Domains =
                [
                    new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] },
                    new SelectorDomain { Key = "business-and-finance/industries/apparel-industry" },
                ],
                Topics = ["fashion-show", "textile"],
                ContentSources = new SelectorContentSources
                {
                    Include = [new SelectorContentSourceRef { ContentPublisherId = ContentPublisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "exhibition" } }],
                },
            };
        }

        internal async Task<SubscriptionModel> SelectorAsync(BackfillModeType backfill = BackfillModeType.Live)
        {
            await using var scope = Host.Services.CreateAsyncScope();

            return (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = Tenant.Id, Name = "ocharo-events", Selector = OcharoLike(), Schema = PostEnvelopeConstants.EventSchema,
                Context = new Dictionary<string, string> { ["catalog"] = "ocharo-fashion" }, BackfillModeType = backfill,
            })).ValueOrThrow();
        }

        /// <summary>Subscribes Ocharo's per-pipeline channel behind the rules filter.</summary>
        internal async Task<SubscriptionModel> ChannelAsync()
        {
            await using var scope = Host.Services.CreateAsyncScope();
            var channel = (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = Tenant.Id, PipelineId = _pipelineId, FilterKey = FilterKey, Schema = PostEnvelopeConstants.EventSchema,
            })).ValueOrThrow();
            _channelId = channel.Id;
            return channel;
        }

        /// <summary>Subscribes a second tenant's selector under the same name.</summary>
        internal async Task<SubscriptionModel> OtherTenantSelectorAsync()
        {
            await using var scope = Host.Services.CreateAsyncScope();
            var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
            var other = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "other", Name = "Other" })).ValueOrThrow();

            return (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = other.Id, Name = "ocharo-events",
                Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] },
            })).ValueOrThrow();
        }

        /// <summary>Saves eight posts on which the selector and the rules filter agree and differ.</summary>
        internal async Task<Seeded> SeedAsync()
        {
            return new(
                Week: await SaveAsync("week", "Tashkent Fashion Week", "A fashion week in the capital.", WeekTags),
                Build: await SaveAsync("build", "Build & Co", "Выставка строительных материалов: аксессуары для дома.", BuildTags),
                Beauty: await SaveAsync("beauty", "Beauty and fashion expo", "Cosmetics and skin care at the expo.", BeautyTags),
                Show: await SaveAsync("show", "Beauty expo", "Cosmetics, skin care and a catwalk show.", ShowTags),
                Texworld: await SaveAsync("texworld", "Texworld", "A textile trade fair.", TradeTags),
                Marathon: await SaveAsync("marathon", "City marathon", "A marathon through the old town.", SportsTags),
                Waiting: await SaveAsync("waiting", "Fashion news", "A fashion show next week.", null),
                Outside: await SaveAsync("outside", "Fashion fair elsewhere", "A fashion fair.", WeekTags, _secondContentSourceId));
        }

        internal async Task<Guid> SaveAsync(
            string key,
            string title,
            string text,
            string[]? tags,
            Guid? from = null)
        {
            await using var scope = Host.Services.CreateAsyncScope();
            var capture = new Capture
            {
                ExternalKey = key, Url = $"https://afisha.example/{key}", RequestUrl = $"https://afisha.example/{key}", FinalUrl = $"https://afisha.example/{key}",
                CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes(text), ContentProjection = $"{title}\n{text}", HttpStatus = 200, ContentType = "text/html",
            };
            var envelope = new PostEnvelope
            {
                Type = PostType.Event, Title = title, Text = text, Language = new PostLanguage { Code = "en" },
                Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
                Tags = [.. (tags ?? []).Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
            };

            return (await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(from ?? _contentSourceId, null, capture, envelope)).ValueOrThrow().Post.Id;
        }

        internal Task<long> EventCountAsync(Guid subscriptionId)
        {
            return CountAsync("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", subscriptionId);
        }

        internal async Task<long> CountAsync(string sql, Guid id)
        {
            return Convert.ToInt64(await ScalarAsync(sql, id));
        }

        internal async Task<string> TextAsync(string sql, Guid id)
        {
            return (string)(await ScalarAsync(sql, id))!;
        }

        internal Task<(int Exit, string Output, string Error)> RunAsync(params string[] arguments)
        {
            return VerbOutput.CaptureAsync((output, error) => SubscriptionsVerb.RunAsync(Host.Services, arguments, output, error, CancellationToken.None));
        }

        private async Task<object?> ScalarAsync(string sql, Guid id)
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("id", id);

            return await command.ExecuteScalarAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await Host.DisposeAsync();
        }
    }
}
