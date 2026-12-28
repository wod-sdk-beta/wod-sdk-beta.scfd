using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODNAME001 reports a type named with a suffix whose role another suffix owns.</summary>
public sealed class SuffixFoldAnalyzerTests
{
    [Fact]
    public async Task Analyze_ShouldNameTheSuffixAndItsRole_WhenATypeEndsInAFold()
    {
        var found = await AnalyzerRun.OfAsync(new SuffixFoldAnalyzer(), "public sealed class OrderStore;");

        found.Select(report => (report.Id, report.GetMessage())).Should().Equal(
            ("WODNAME001", "'OrderStore' ends in the folded suffix 'Store'; name the role Repository (constructs.md § Folds)"));
    }

    [Theory]
    [InlineData("public interface IRateProvider;", "Provider")]
    [InlineData("public sealed record PriceMap;", "Map")]
    [InlineData("public readonly record struct TagFilter;", "Filter")]
    [InlineData("public sealed class PollingHostedService;", "HostedService")]
    [InlineData("public static class Outer { private sealed class NameResolver; }", "Resolver")]
    [InlineData("public partial class OrderStore; public partial class OrderStore;", "Store")]
    public async Task Analyze_ShouldReportTheType_WhateverItsKind(string code, string suffix)
    {
        var found = await AnalyzerRun.OfAsync(new SuffixFoldAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should().Contain($"folded suffix '{suffix}'");
    }

    [Theory]
    [InlineData("public sealed class Resource;")]
    [InlineData("public sealed class Bitmap;")]
    [InlineData("public sealed class OrderRepository;")]
    [InlineData("public sealed class MapperOfSources;")]
    public async Task Analyze_ShouldReportNothing_WhenTheLastWordIsNoFold(string code)
    {
        var found = await AnalyzerRun.OfAsync(new SuffixFoldAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("public sealed class CorrectedTimeProvider : System.TimeProvider;")]
    [InlineData("public sealed class ScopeProvider : System.IServiceProvider { public object GetService(System.Type type) => type; }")]
    public async Task Analyze_ShouldReportNothing_WhenAFrameworkBaseGivesTheWord(string code)
    {
        var found = await AnalyzerRun.OfAsync(new SuffixFoldAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_ShouldReportAHostedService_ThoughTheFrameworkGivesTheWord()
    {
        const string Host = "namespace Microsoft.Extensions.Hosting { public interface IWorker; public interface IHostedService : IWorker; "
            + "public abstract class BackgroundService : IHostedService; } ";

        var found = await AnalyzerRun.OfAsync(new SuffixFoldAnalyzer(),
            Host + "public sealed class PollingHostedService : Microsoft.Extensions.Hosting.BackgroundService;");

        found.Should().Contain(report => report.GetMessage().StartsWith("'PollingHostedService'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Analyze_ShouldReportBoth_WhenTheWordComesFromTheReposOwnContract()
    {
        var found = await AnalyzerRun.OfAsync(new SuffixFoldAnalyzer(), "public interface IKeyStore; public sealed class FileKeyStore : IKeyStore;");

        found.Should().HaveCount(2);
    }

    [Fact]
    public async Task Analyze_ShouldPassTheListedNames_AndReportEveryOtherName()
    {
        const string Listed = "# kept names\n*ContentSource\n\n  TagMap  \n";

        var found = await AnalyzerRun.WithFilesAsync(new SuffixFoldAnalyzer(),
            "public sealed class ContentSource; public sealed class SearchContentSource; public sealed class TagMap; "
            + "public sealed class PriceTagMap; public sealed class EventSource;",
            [("/repo/SuffixFoldAllowed.txt", Listed)]);

        found.Select(report => report.GetMessage().Split('\'')[1]).Order().Should().Equal("EventSource", "PriceTagMap");
    }

    [Fact]
    public async Task Analyze_ShouldReadNoNames_FromAnotherExtraFile()
    {
        var found = await AnalyzerRun.WithFilesAsync(new SuffixFoldAnalyzer(), "public sealed class TagMap;", [("/repo/BannedSymbols.txt", "TagMap")]);

        found.Should().ContainSingle();
    }
}
