using Scfd.Tests.Architecture.Naming;

namespace Scfd.Tests.Architecture.Assertions;

/// <summary>No assertion hangs on a <c>?.</c>: <c>x?.Y.Should()</c> checks nothing when <c>x</c> is null.</summary>
/// <remarks>Write <c>(x?.Y).Should()</c>, which also fails on the null.</remarks>
public sealed class SkippedAssertionTests
{
    [Fact]
    public void Assertions_ShouldRunOnANullToo_InEveryTestProject()
    {
        string root = SolutionAssemblies.SolutionFolder();
        string[] files = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))];
        // A scan that reads no assertion would pass on anything.
        Assert.Contains(files, path => File.ReadAllText(path).Contains(".Should()", StringComparison.Ordinal));

        string[] skipped = [.. files.SelectMany(path => Skipped(File.ReadAllText(path)).Select(line => $"{Path.GetRelativePath(root, path)}:{line}"))];

        Assert.True(skipped.Length == 0, string.Join(Environment.NewLine, skipped));
    }

    [Theory]
    [InlineData("x?.Y.Should().Be(1);", true)]
    [InlineData("x?[0].Should().Be(1);", true)]
    [InlineData("(await Read(id, () => 1))?.Name.Should().BeNull();", true)]
    [InlineData("x.Y?.Find<A>(\"(\", y => y.B(1))!.Z\n    .Should().Be(1);", true)]
    [InlineData("(x?.Y).Should().Be(1);", false)]
    [InlineData("list.Select(x => x?.Y).Should().Equal(1);", false)]
    [InlineData("(isOn ? a : b).Should().Be(x?.Y);", false)]
    [InlineData("var y = x?.Y; y.Should().Be(1);", false)]
    [InlineData("// x?.Y.Should()", false)]
    public void Skipped_ShouldFindAnAssertion_OnlyWhereANullPassesIt(string code, bool isSkipped)
    {
        Assert.Equal(isSkipped, Skipped(code).Any());
    }

    /// <summary>Returns the line of each assertion a null skips, in the source without its comments and texts.</summary>
    private static IEnumerable<int> Skipped(string source)
    {
        string code = SourceNameTests.StringOrComment().Replace(source, match => new string('\n', match.Value.Count(sign => sign == '\n')));

        return Enumerable.Range(1, Math.Max(0, code.Length - 1)).Where(at => code[at - 1] == '?' && code[at] is ('.' or '[') && IsAsserted(code, at))
            .Select(at => code.AsSpan(0, at).Count('\n') + 1);
    }

    /// <summary>Tells whether the chain of members, calls and indexes that starts here asserts.</summary>
    private static bool IsAsserted(string code, int start)
    {
        int brackets = 0, types = 0;
        for (int at = start; at < code.Length; at++)
        {
            char sign = code[at];
            if (sign is '(' or '[')
                brackets++;
            else if (sign is ')' or ']')
                brackets--;
            else if (brackets > 0)
                continue;
            else if (sign is '<' or '>')
                types += sign == '<' ? 1 : -1;
            else if (string.CompareOrdinal(code, at, ".Should(", 0, 8) == 0)
                return true;
            else if (!char.IsLetterOrDigit(sign) && !char.IsWhiteSpace(sign) && sign is not ('_' or '.' or '?' or '!') && !(sign == ',' && types > 0))
                return false;

            // The chain ends with the brackets it stands in.
            if (brackets < 0 || types < 0)
                return false;
        }

        return false;
    }
}
