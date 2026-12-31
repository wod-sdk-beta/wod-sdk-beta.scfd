using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODNAME002 reports a request type or a method that reads under a 'List' name.</summary>
public sealed class ReadNameAnalyzerTests
{
    private const string Usings = "using System.Collections.Generic; using System.Threading.Tasks; ";

    [Fact]
    public async Task Analyze_ShouldNameTheMethodAndItsReplacement_AtTheIdentifier()
    {
        const string Code = "class C { System.Threading.Tasks.Task ListPostsAsync() => null!; }";

        var found = await AnalyzerRun.OfAsync(new ReadNameAnalyzer(), Code);

        var report = found.Should().ContainSingle().Which;
        report.Id.Should().Be("WODNAME002");
        report.GetMessage().Should().Be("'ListPostsAsync' reads with 'List'; name it 'GetAll…', or 'Get…' when the name says which ones");
        report.Location.SourceSpan.Start.Should().Be(Code.IndexOf("ListPostsAsync", StringComparison.Ordinal));
        report.Location.SourceSpan.Length.Should().Be("ListPostsAsync".Length);
    }

    [Theory]
    [InlineData("record ListPostsQuery;", "ListPostsQuery", "Query")]
    [InlineData("class PostListQuery;", "PostListQuery", "Query")]
    [InlineData("class ListTenantsCommand;", "ListTenantsCommand", "Command")]
    [InlineData("struct TenantListCommand;", "TenantListCommand", "Command")]
    [InlineData("readonly record struct ListRunsRequest;", "ListRunsRequest", "Request")]
    [InlineData("record OlxListRequest;", "OlxListRequest", "Request")]
    public async Task Analyze_ShouldReportTheRequestType_InEitherForm(
        string code,
        string type,
        string suffix)
    {
        var found = await AnalyzerRun.OfAsync(new ReadNameAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should().Be($"'{type}' reads with 'List'; name it '{{Domain}}GetAll{suffix}'");
    }

    [Theory]
    [InlineData("class C { Task List() => null!; }")]
    [InlineData("class C { Task<int> ListAsync() => null!; }")]
    [InlineData("class C { ValueTask ListAsync() => default; }")]
    [InlineData("class C { ValueTask<int> ListPostsAsync() => default; }")]
    [InlineData("class C { IReadOnlyList<int> ListPosts() => []; }")]
    [InlineData("class C { int[] ListIds() => []; }")]
    [InlineData("class C { IAsyncEnumerable<int> ListPosts() => null!; }")]
    [InlineData("class C { System.Collections.IEnumerable ListPosts() => null!; }")]
    [InlineData("class C { public Task<object> List(int page) => null!; }")]
    [InlineData("class C { public async Task ListPosts_ShouldWork() => await Task.CompletedTask; }")]
    [InlineData("static class C { public static Task ListAsync(this object source) => null!; }")]
    [InlineData("interface IReader { Task ListAsync(); }")]
    public async Task Analyze_ShouldReportTheMethod_WhenItReturnsATaskOrASequence(string code)
    {
        var found = await AnalyzerRun.OfAsync(new ReadNameAnalyzer(), Usings + code);

        found.Should().ContainSingle();
    }

    [Theory]
    [InlineData("abstract class Reader { public abstract Task ListAsync(); } class C : Reader { public override Task ListAsync() => null!; }")]
    [InlineData("interface IReader { Task ListAsync(); } class C : IReader { public Task ListAsync() => null!; }")]
    [InlineData("interface IReader { Task ListAsync(); } class C : IReader { Task IReader.ListAsync() => null!; }")]
    [InlineData("interface IReader<T> { Task<T> ListAsync(); } struct C : IReader<int> { public Task<int> ListAsync() => null!; }")]
    public async Task Analyze_ShouldReportTheContractAlone_WhenAMethodOverridesOrImplementsIt(string code)
    {
        var source = Usings + code;

        var found = await AnalyzerRun.OfAsync(new ReadNameAnalyzer(), source);

        found.Should().ContainSingle().Which.Location.SourceSpan.Start.Should().Be(source.IndexOf("ListAsync", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("class C { Task ListingsAsync() => null!; }")]
    [InlineData("class C { Task ListenAsync() => null!; }")]
    [InlineData("class Regex; class C { Regex ListItem() => null!; }")]
    [InlineData("class AppError; class C { AppError ListFailure() => null!; }")]
    [InlineData("class C { string ListText() => \"\"; }")]
    [InlineData("class C { void M() { Task ListAsync() => null!; } }")]
    [InlineData("interface ListFeed { Task ReadAsync(); } class C : ListFeed { Task ListFeed.ReadAsync() => null!; }")]
    [InlineData("class ShoppingList;")]
    [InlineData("class ContentSourcePostListPage;")]
    [InlineData("class ListingQuery;")]
    [InlineData("class ListPosts;")]
    [InlineData("interface IPostListQuery;")]
    public async Task Analyze_ShouldReportNothing_WhenTheNameIsNoListRead(string code)
    {
        var found = await AnalyzerRun.OfAsync(new ReadNameAnalyzer(), Usings + code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("partial class ListPostsQuery; partial class ListPostsQuery;")]
    [InlineData("partial class C { private partial System.Threading.Tasks.Task ListAsync(); private partial System.Threading.Tasks.Task ListAsync() => null!; }")]
    public async Task Analyze_ShouldReportOnce_WhenTheDeclarationIsPartial(string code)
    {
        var found = await AnalyzerRun.OfAsync(new ReadNameAnalyzer(), code);

        found.Should().ContainSingle();
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenTheCodeIsGenerated()
    {
        var found = await AnalyzerRun.OfAsync(
            new ReadNameAnalyzer(),
            "// <auto-generated />\nrecord ListPostsQuery; class C { System.Threading.Tasks.Task ListAsync() => null; }");

        found.Should().BeEmpty();
    }
}
