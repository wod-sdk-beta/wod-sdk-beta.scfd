using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODFMT002 reports a long or multi-line return type that does not take one type argument per line.</summary>
public sealed class ReturnTypeLayoutAnalyzerTests
{
    // 75 characters, so a return type that holds it runs past the limit with the modifiers and the name.
    private const string Long = "UpsertOutcomeModelOfTheSourceCollectionPublisherRegistrationWithItsCategory";

    [Fact]
    public async Task Analyze_ShouldNameTheShape_AtTheReturnType()
    {
        const string Code = "class C {\n    Task<Result<A,\n        B>> Upsert() => null;\n}";

        var found = await AnalyzerRun.OfAsync(new ReturnTypeLayoutAnalyzer(), Code);

        var report = found.Should().ContainSingle().Which;
        report.Id.Should().Be("WODFMT002");
        report.GetMessage().Should().Be("'Upsert' has a return type over several lines in another shape; end the first "
            + "line at 'Task<Result<', put each type argument on its own line and start the next with '>> Upsert('");
        report.Location.SourceSpan.Start.Should().Be(Code.IndexOf("Task", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(120, 0)]
    [InlineData(121, 1)]
    public async Task Analyze_ShouldCountTheLineUpToTheParenthesis_NotTheParameters(int length, int reports)
    {
        const string Type = "    public Task<Result<A, B>> ";
        var head = Type + new string('N', length - Type.Length - 1) + "(";

        var found = await AnalyzerRun.OfAsync(
            new ReturnTypeLayoutAnalyzer(),
            "class C {\n" + head + "int first, int second) => null;\n}");

        found.Should().HaveCount(reports);
    }

    [Theory]
    [InlineData("class C {\n    public async Task<Result<" + Long + ", Failure>> UpsertAsync(int a) => null;\n}")]
    [InlineData("interface I {\n    Task<Result<" + Long + ", RangeWriteFailureModel>> UpsertRangeAsync(int a);\n}")]
    [InlineData("class C {\n    private async Task<(" + Long + " Row, bool IsNew)> ReadTheRowAsync() => default;\n}")]
    [InlineData("class C : I {\n    Task<IReadOnlyList<" + Long + ">> "
        + "IRepositoryOfThePublishers.GetAllAsync() => null;\n}")]
    [InlineData("class C {\n    public Task<Result<" + Long + ", Failure>> GetAsync<TEntity, TKey>() => null;\n}")]
    [InlineData("delegate Task<Result<" + Long + ", RangeWriteFailureModel>> UpsertRangeHandler(int a);")]
    [InlineData("class C { void M() {\n    static Task<Result<"
        + Long + ", RangeWriteFailureModel>> Local() => null;\n} }")]
    [InlineData("class C {\n    public IReadOnlyList<" + Long + "> "
        + "GetThePublishersOfTheSourceCollection() => null;\n}")]
    public async Task Analyze_ShouldReportTheMember_WhenItsLineRunsOver(string code)
    {
        var found = await AnalyzerRun.OfAsync(new ReturnTypeLayoutAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should().Contain("characters up to its '('");
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenEveryKindOfMemberTakesTheShape()
    {
        const string Code = """
            using System.Threading.Tasks;

            public delegate Task<Result<
                A,
                B
            >> Handler(int a);

            interface I
            {
                Task<Result<
                    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
                    IReadOnlyList<RangeWriteFailureModel>
                >> UpsertRangeAsync(int a);

                IReadOnlyDictionary<
                    string,
                    int
                > Counts();
            }

            class C : I
            {
                public async Task<Result<
                    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
                    IReadOnlyList<RangeWriteFailureModel>
                >> UpsertRangeAsync(
                    int a) => null;

                [Obsolete]
                private async Task<(
                    Guid Id,
                    IReadOnlyList<(int Left, int Right)> Pairs
                )> ReadAsync() => default;

                Task<Result<
                    A,
                    B
                >> IRepository<Publisher>.GetAsync<TKey>(TKey key) => null;

                private static (
                    int First,
                    int Second
                )? Find() => null;

                Task<List<
                    A
                >[]> Arrays() => null;

                void M()
                {
                    static ValueTask<(
                        int,
                        int
                    )?> Local() => default;
                }
            }
            """;

        var found = await AnalyzerRun.OfAsync(new ReturnTypeLayoutAnalyzer(), Code);

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenTheShapeHasWindowsLineEndings()
    {
        var found = await AnalyzerRun.OfAsync(
            new ReturnTypeLayoutAnalyzer(),
            "class C {\r\n    Task<Result<\r\n        A,\r\n        B\r\n    >> M() => null;\r\n}");

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenAnArgumentAloneRunsOverTheLimit()
    {
        var found = await AnalyzerRun.OfAsync(
            new ReturnTypeLayoutAnalyzer(),
            "class C {\n    Task<Result<\n        Dictionary<" + Long + ", " + Long + ">,\n"
            + "        B\n    >> M() => null;\n}");

        found.Should().BeEmpty();
    }

    // Each case breaks one part of the shape: class C { {declaration} }, the member at 4 spaces.
    [Theory]
    [InlineData("Task<Result<A,\n        B\n    >> M()")]
    [InlineData("Task<Result<\n        A, B\n    >> M()")]
    [InlineData("Task<Result<\n        A\n        , B\n    >> M()")]
    [InlineData("Task<Result<\n        A,\n        B>> M()")]
    [InlineData("Task<Result<\n        A,\n        B\n        >> M()")]
    [InlineData("Task<Result<\n            A,\n            B\n    >> M()")]
    [InlineData("Task<Result<\n        A,\n        B\n    > > M()")]
    [InlineData("Task<Result<\n        A,\n        B\n    >\n    > M()")]
    [InlineData("Task<Result<\n        A,\n        B\n    >>\n    M()")]
    [InlineData("Task<Result<\n        A,\n        B\n    >> M\n    ()")]
    [InlineData("Task<Result<\n        A,\n\n        B\n    >> M()")]
    [InlineData("Task<\n    Result<\n        A,\n        B\n    >> M()")]
    [InlineData("public\n    Task<Result<\n        A,\n        B\n    >> M()")]
    [InlineData("Task<\n        Result<A, B>\n    > M()")]
    [InlineData("Task<Result<\n        Dictionary<\n            A,\n            B>,\n        C\n    >> M()")]
    [InlineData("Task<(\n        int A, int B\n    )> M()")]
    [InlineData("Task<IReadOnlyList<Guid\n    >> M()")]
    public async Task Analyze_ShouldReportTheMemberOnce_WhenAMultiLineTypeBreaksTheShape(string declaration)
    {
        var code = "class C {\n    " + declaration + " => null;\n}";

        var found = await AnalyzerRun.OfAsync(new ReturnTypeLayoutAnalyzer(), code);

        found.Should().ContainSingle();
    }

    [Theory]
    [InlineData("class C { Task<Result<A, B>> M() => null; }")]
    [InlineData("class C { (int, string) M() => default; }")]
    [InlineData("class C {\n    public Task<Result<A, B>> M(int first" + Long + ", int second"
        + Long + ") => null;\n}")]
    [InlineData("class C {\n    public string Get" + Long + Long + "() => null;\n}")]
    [InlineData("class C {\n    public " + Long + Long + "[] M() => null;\n}")]
    [InlineData("class C {\n    public Task<Result<" + Long + ", Failure>> TheProperty { get; } = null;\n}")]
    [InlineData("class C {\n    public static Task<Result<" + Long + ", Failure>> operator +(C a, C b) => null;\n}")]
    [InlineData("class C { object F = Task<Result<\n A, B>> (int a) => null; }")]
    public async Task Analyze_ShouldReportNothing_WhenTheTypeFitsOrTheMemberIsNotCovered(string code)
    {
        var found = await AnalyzerRun.OfAsync(new ReturnTypeLayoutAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Task<Result<A, // first\n        B>> M()")]
    [InlineData("Task<Result<A, /* second */\n        B>> M()")]
    [InlineData("Task<Result<\n#if DEBUG\n        A,\n#endif\n        B>> M()")]
    [InlineData("Task<Result<A,\n        B>> // trailing\n    M()")]
    public async Task Analyze_ShouldReportNothing_WhenACommentOrADirectiveStandsInTheType(string declaration)
    {
        var code = "class C {\n    " + declaration + " => null;\n}";

        var found = await AnalyzerRun.OfAsync(new ReturnTypeLayoutAnalyzer(), code);

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Analyze_ShouldStillReadTheType_WhenCommentsStandAroundTheDeclaration()
    {
        var found = await AnalyzerRun.OfAsync(
            new ReturnTypeLayoutAnalyzer(),
            "class C {\n    /// <summary>Gets.</summary>\n    // note\n"
            + "    Task<Result<A,\n        B>> M( // first\n        int a) => null;\n}");

        found.Should().ContainSingle();
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenTheCodeIsGenerated()
    {
        var found = await AnalyzerRun.OfAsync(
            new ReturnTypeLayoutAnalyzer(),
            "// <auto-generated />\nclass C { Task<Result<A,\n B>> M() => null; }");

        found.Should().BeEmpty();
    }
}
