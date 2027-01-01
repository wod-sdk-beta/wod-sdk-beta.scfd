using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODNAME003 reports a repository's method that does not start with an accepted verb.</summary>
public sealed class RepositoryMethodNameAnalyzerTests
{
    private const string Usings = "using System; using System.Threading.Tasks; ";

    private const string Helpers = "; a helper starts 'Validate' for an error, 'To' for a converted value, and only a "
        + "non-public one 'Read' for a database read or 'Build' for SQL or a command (repository.md § Method names)";

    private const string PublicRead = "is a public operation, so start it with 'Get'";

    private const string PublicSql = "is a public operation, so start it with 'Get' for a read or the verb for its write, "
        + "and end it in neither 'Sql' nor 'Command'";

    [Fact]
    public async Task Analyze_ShouldNameTheMethodAndItsFix_AtTheIdentifier()
    {
        const string Code = "class PostRepository\n{\n    void LoadPosts() { }\n}";

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), Code);

        var report = found.Should().ContainSingle().Which;
        report.Id.Should().Be("WODNAME003");
        report.GetMessage().Should().Be(
            "'LoadPosts' does not start with an accepted verb, so start it with the verb for what it does" + Helpers);
        report.Location.SourceSpan.Start.Should().Be(Code.IndexOf("LoadPosts", StringComparison.Ordinal));
        report.Location.SourceSpan.Length.Should().Be("LoadPosts".Length);
        report.Location.GetLineSpan().StartLinePosition.Line.Should().Be(2);
    }

    [Theory]
    [InlineData("LoadAsync")]
    [InlineData("QueryAsync")]
    [InlineData("ScanAsync")]
    [InlineData("SampleAsync")]
    [InlineData("ListAsync")]
    [InlineData("ParseRow")]
    [InlineData("MapRow")]
    [InlineData("DailyAsync")]
    [InlineData("BatchError")]
    [InlineData("AssetsOf")]
    [InlineData("SettingsAsync")]
    [InlineData("SettlesAsync")]
    [InlineData("AddressOf")]
    [InlineData("IssueAsync")]
    [InlineData("Gets")]
    [InlineData("read")]
    [InlineData("_Read")]
    [InlineData("IORead")]
    public async Task Analyze_ShouldReportTheMethod_WhenItsFirstWholeWordIsNoAcceptedVerb(string name)
    {
        var code = $"class PostRepository {{ void {name}() {{ }} }}";

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should()
            .Be($"'{name}' does not start with an accepted verb, so start it with the verb for what it does{Helpers}");
    }

    [Theory]
    [InlineData("CreateCommand")]
    [InlineData("CreateCommandAsync")]
    [InlineData("ReadbackCommand")]
    [InlineData("UpsertSql")]
    [InlineData("InsertSqlAsync")]
    [InlineData("ExecuteCommandAsync")]
    [InlineData("ToSql")]
    [InlineData("Sql")]
    [InlineData("Command")]
    public async Task Analyze_ShouldAskForBuild_WhenTheNameIsOfSqlOrACommand(string name)
    {
        var code = $"class PostRepository {{ void {name}() {{ }} }}";

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should()
            .Be($"'{name}' ends in 'Sql' or 'Command', so start it with 'Build'{Helpers}");
    }

    [Theory]
    [InlineData("ValidateRange")]
    [InlineData("ReadDailyCountsAsync")]
    [InlineData("ToAssets")]
    [InlineData("GetByIdAsync")]
    [InlineData("Get2Async")]
    [InlineData("UpsertRangeAsync")]
    [InlineData("ExistsAsync")]
    [InlineData("IsKnown")]
    [InlineData("Set")]
    [InlineData("SetAsync")]
    [InlineData("SettleAsync")]
    [InlineData("Build")]
    [InlineData("BuildCommand")]
    [InlineData("BuildUpsertSql")]
    [InlineData("BuildUpsertSqlAsync")]
    [InlineData("BuildCommandAsync")]
    [InlineData("ReadCommandsAsync")]
    [InlineData("ReadSqlState")]
    public async Task Analyze_ShouldReportNothing_WhenTheNameStartsWithAnAcceptedVerb(string name)
    {
        var code = $"class PostRepository {{ void {name}() {{ }} }}";

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("class PostRepository { public void ReadAsync() { } }", "ReadAsync")]
    [InlineData("class PostRepository { public static void BuildIndexAsync() { } }", "BuildIndexAsync")]
    [InlineData("interface IPostRepository { void ReadAsync(); }", "ReadAsync")]
    [InlineData("internal interface IPostRepository { public void Build() { } }", "Build")]
    [InlineData("interface IPostRepository { void ReadAsync(); } "
        + "class PostRepository : IPostRepository { public void ReadAsync() { } }", "ReadAsync")]
    public async Task Analyze_ShouldAskForGet_WhenAPublicOperationStartsWithAHelpersVerb(
        string code,
        string name)
    {
        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        var report = found.Should().ContainSingle().Which;
        report.GetMessage().Should().Be($"'{name}' {PublicRead}{Helpers}");
        report.Location.SourceSpan.Start.Should().Be(code.IndexOf(name, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("BuildUpsertSql")]
    [InlineData("BuildCommandAsync")]
    [InlineData("ReadCommandAsync")]
    [InlineData("UpsertSql")]
    [InlineData("GetUpsertSqlAsync")]
    public async Task Analyze_ShouldReportOneFault_WhenAPublicNameIsOfSqlOrACommand(string name)
    {
        var code = $"interface IPostRepository {{ void {name}(); }}";

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should().Be($"'{name}' {PublicSql}{Helpers}");
    }

    [Theory]
    [InlineData("class PostRepository { internal void ReadAsync() { } }")]
    [InlineData("class PostRepository { protected void ReadAsync() { } }")]
    [InlineData("class PostRepository { protected internal void BuildCommand() { } }")]
    [InlineData("class PostRepository { private protected void BuildCommand() { } }")]
    [InlineData("class PostRepository { private void BuildUpsertSql() { } }")]
    [InlineData("interface IPostRepository { private void ReadAsync() { } }")]
    [InlineData("interface ISource { void ReadAsync(); } class PostRepository : ISource { public void ReadAsync() { } }")]
    public async Task Analyze_ShouldReportNothing_WhenAHelpersVerbIsNotAPublicOperation(string code)
    {
        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("class PostRepository { public void Load() { } }")]
    [InlineData("class PostRepository { private static void Load() { } }")]
    [InlineData("static class PostRepository { internal static void Load(this object source) { } }")]
    [InlineData("class Repository { protected virtual void Load() { } }")]
    [InlineData("abstract class PostRepository { public abstract void Load(); }")]
    [InlineData("class PostRepository<TKey> { Task<T> LoadAsync<T>() => null!; }")]
    [InlineData("record PostRepository { void Load() { } }")]
    [InlineData("record class PostRepository(int Id) { void Load() { } }")]
    [InlineData("class Outer { private sealed class PostRepository { void Load() { } } }")]
    [InlineData("interface IPostRepository { Task LoadAsync(); }")]
    [InlineData("interface IPostRepository { void Load() { } }")]
    [InlineData("interface IPostRepository<T> { static abstract T Load(); }")]
    public async Task Analyze_ShouldReportTheMethod_WhateverItsTypeAndAccess(string code)
    {
        var source = Usings + code;

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), source);

        found.Should().ContainSingle().Which.Location.SourceSpan.Start.Should()
            .Be(source.IndexOf("Load", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("partial class PostRepository { } partial class PostRepository { void Load() { } }")]
    [InlineData("partial class PostRepository { private partial void Load(); private partial void Load() { } }")]
    [InlineData("partial class PostRepository { partial void Load(); } "
        + "partial class PostRepository { partial void Load() { } }")]
    public async Task Analyze_ShouldReportOnce_WhenTheDeclarationIsPartial(string code)
    {
        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().ContainSingle().Which.Location.SourceSpan.Start.Should()
            .Be(code.IndexOf("Load", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("class PostRepository { public override bool Equals(object? other) => false; }")]
    [InlineData("class Base { public virtual void Load() { } } "
        + "class PostRepository : Base { public override void Load() { } }")]
    public async Task Analyze_ShouldReportNothing_WhenTheMethodOverridesAnother(string code)
    {
        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("interface ISource { void Load(); } class PostRepository : ISource { void ISource.Load() { } }")]
    [InlineData("interface ISource { void Load(); } class PostRepository : ISource { public void Load() { } }")]
    [InlineData("interface ISource<T> { T Load(); } class PostRepository : ISource<int> { public int Load() => 0; }")]
    [InlineData("interface ISource { void Load(); } interface IFeed : ISource { } "
        + "class PostRepository : IFeed { public void Load() { } }")]
    [InlineData("class PostRepository : IComparable { public int CompareTo(object? other) => 0; }")]
    [InlineData("class PostRepository : IEquatable<int> { public bool Equals(int other) => false; }")]
    public async Task Analyze_ShouldReportNothing_WhenAnotherContractFixesTheName(string code)
    {
        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), Usings + code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("class PostRepository : IPostRepository { public void Load() { } }")]
    [InlineData("class PostRepository : IPostRepository { void IPostRepository.Load() { } }")]
    [InlineData("abstract class PostRepository : IPostRepository { public abstract void Load(); } "
        + "class CachedPostRepository : PostRepository { public override void Load() { } }")]
    [InlineData("interface ISource { void Load(); } "
        + "class PostRepository : ISource, IPostRepository { public void Load() { } }")]
    public async Task Analyze_ShouldReportTheInterfaceAlone_WhenARepositoryContractInSourceNamesTheMethod(string code)
    {
        var source = "interface IPostRepository { void Load(); } " + code;

        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), source);

        found.Should().ContainSingle().Which.Location.SourceSpan.Start.Should()
            .Be(source.IndexOf("Load", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Analyze_ShouldReportTheImplementation_WhenItsRepositoryContractIsNotInSource()
    {
        const string Code = "class PostRepository : IPostRepository { public void Load() { } }";

        var found = await AnalyzerRun.WithReferenceAsync(
            new RepositoryMethodNameAnalyzer(),
            Code,
            "public interface IPostRepository { void Load(); }");

        found.Should().ContainSingle().Which.Location.SourceSpan.Start.Should()
            .Be(Code.IndexOf("Load", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("class PostRepository { public static PostRepository operator +(PostRepository a, int b) => a; }")]
    [InlineData("class PostRepository { public static implicit operator int(PostRepository a) => 0; }")]
    [InlineData("class PostRepository { public PostRepository() { } static PostRepository() { } "
        + "~PostRepository() { } }")]
    [InlineData("class PostRepository { int Total { get; set; } int Loaded => 0; event Action Changed; }")]
    [InlineData("class PostRepository { int this[int index] => 0; }")]
    [InlineData("class PostRepository { void Read() { void Load() { } Load(); } }")]
    [InlineData("record PostRepository(int Id);")]
    [InlineData("class PostRepositoryFactory { void Load() { } }")]
    [InlineData("class PostRepositories { void Load() { } }")]
    [InlineData("struct PostRepository { void Load() { } }")]
    [InlineData("record struct PostRepository { void Load() { } }")]
    [InlineData("class PostRepository { class Row { void Load() { } } }")]
    public async Task Analyze_ShouldReportNothing_WhenTheRuleDoesNotApply(string code)
    {
        var found = await AnalyzerRun.OfAsync(new RepositoryMethodNameAnalyzer(), Usings + code);

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenTheCodeIsGenerated()
    {
        var found = await AnalyzerRun.OfAsync(
            new RepositoryMethodNameAnalyzer(),
            "// <auto-generated />\nclass PostRepository { void Load() { } }");

        found.Should().BeEmpty();
    }
}
