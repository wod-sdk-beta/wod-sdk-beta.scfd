using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODDOC001 reports an undocumented implementation, only where its build property switches it on.</summary>
public sealed class InterfaceDocumentationAnalyzerTests
{
    private const string Reader = """
        public interface IReader { void Read(); void Close(); }
        public sealed class Reader : IReader
        {
            public void Read() { }
            /// <inheritdoc />
            public void Close() { }
        }
        """;

    [Fact]
    public async Task Analyze_ShouldReportAnImplementation_WhenItInheritsNoDocs()
    {
        var found = await AnalyzerRun.OfAsync(new InterfaceDocumentationAnalyzer(), Reader, ("build_property.RequireInheritdoc", "true"));

        found.Select(report => (report.Id, report.GetMessage())).Should()
            .Equal(("WODDOC001", "Document interface implementation 'Read' with a root-level <inheritdoc />"));
    }

    [Theory]
    [InlineData("public interface INamed { string Name { get; } } public sealed record Person(string Name) : INamed;")]
    [InlineData("public interface INamed { string Name { get; } } public readonly record struct Key(string Name) : INamed;")]
    [InlineData("public sealed record Point(int X);")]
    [InlineData("public interface IReader { void Read(); } public partial class Reader : IReader { public partial void Read(); }\n"
        + "public partial class Reader { /// <inheritdoc />\n public partial void Read() { } }")]
    public async Task Analyze_ShouldReportNothing_WhenTheMemberHasNoPlaceForADocOrCarriesIt(string code)
    {
        var found = await AnalyzerRun.OfAsync(new InterfaceDocumentationAnalyzer(), code, ("build_property.RequireInheritdoc", "true"));

        found.Should().BeEmpty();
    }

    [Theory]
    [InlineData("public sealed class Reader : IReader { void IReader.Read() { } }", "IReader.Read")]
    [InlineData("public static class Outer { private sealed class Reader : IReader { public void Read() { } } }", "Read")]
    [InlineData("public sealed record Reader(int Size) : IReader { public void Read() { } }", "Read")]
    public async Task Analyze_ShouldReportTheMember_WhateverItsTypeOrForm(string code, string member)
    {
        var found = await AnalyzerRun.OfAsync(new InterfaceDocumentationAnalyzer(), "public interface IReader { void Read(); } " + code,
            ("build_property.RequireInheritdoc", "true"));

        found.Should().ContainSingle().Which.GetMessage().Should().Contain($"'{member}'");
    }

    [Theory]
    [InlineData("false")]
    [InlineData("")]
    public async Task Analyze_ShouldReportNothing_WhenTheBuildPropertyIsNotTrue(string gate)
    {
        var found = await AnalyzerRun.OfAsync(new InterfaceDocumentationAnalyzer(), Reader, ("build_property.RequireInheritdoc", gate));

        found.Should().BeEmpty();
    }
}
