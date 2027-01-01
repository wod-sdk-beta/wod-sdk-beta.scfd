using System.Text.RegularExpressions;
using Scfd.Tests.Architecture.Naming;

namespace Scfd.Tests.Architecture.Assertions;

/// <summary>Every test is named <c>{Unit}_Should{Expectation}_When{Condition}</c>; the condition is optional.</summary>
public sealed partial class TestNameTests
{
    [Fact]
    public void TestMethods_ShouldStateAUnitAndAnExpectation_InEveryTestProject()
    {
        string root = SolutionAssemblies.SolutionFolder();
        (string File, string Method)[] tests = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, File: Path.GetRelativePath(root, path)))
            .Where(source => !source.File.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(source => Methods(File.ReadAllText(source.Path)).Select(method => (source.File, method)))];
        // A scan that finds no test would pass on anything.
        Assert.NotEmpty(tests);

        string[] misnamed = [.. tests.Where(test => !Shape().IsMatch(test.Method)).Select(test => $"{test.File}: {test.Method}")];

        Assert.True(misnamed.Length == 0, string.Join(Environment.NewLine, misnamed));
    }

    /// <summary>Returns the name of each test method, reading the source without its comments and texts.</summary>
    private static IEnumerable<string> Methods(string source)
    {
        return TestMethod()
            .Matches(SourceNameTests.StringOrComment().Replace(source, " "))
            .Select(match => match.Groups["name"].Value);
    }

    [GeneratedRegex(@"\[\s*(?:Fact|Theory)\b[^;]*?\bpublic\b[^;{}()=]*?\s(?<name>\w+)\s*(?:<[^()]*>)?\(")]
    private static partial Regex TestMethod();

    [GeneratedRegex(@"^[A-Z]\w*?_Should[A-Z]")]
    private static partial Regex Shape();
}
