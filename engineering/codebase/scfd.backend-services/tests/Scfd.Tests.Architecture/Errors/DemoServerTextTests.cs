using System.Text.RegularExpressions;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace Scfd.Tests.Architecture.Errors;

/// <summary>The console's demo answers in the server's own words, in every language.</summary>
public sealed partial class DemoServerTextTests
{
    private const string OwnPrefix = "demo.";
    private const string LabelPrefix = "label.";
    private const string DomainPrefix = "label.domains.";

    private static readonly string Root = SolutionAssemblies.SolutionFolder();

    /// <summary>The words of each language as the demo holds them, by key.</summary>
    private static readonly IReadOnlyDictionary<string, string> English = Demo("English"), Russian = Demo("Russian"), Uzbek = Demo("Uzbek");

    [Fact]
    public void Sentences_ShouldBeTheServers_WhenTheyCarryItsKey()
    {
        var declared = SolutionAssemblies.Read().SelectMany(assembly => assembly.DeclaredErrorTexts()).ToLookup(text => text.Key, StringComparer.Ordinal);
        var keys = English.Keys.Where(key => !key.StartsWith(OwnPrefix, StringComparison.Ordinal) && !key.StartsWith(LabelPrefix, StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(keys);
        Assert.All(keys, key =>
        {
            var text = declared[key].First();
            Assert.Equal((text.Text, text.Translations["ru"], text.Translations["uz"]), Words(key));
        });
    }

    [Fact]
    public void Labels_ShouldBeTheServers_WhenTheyAreNotTheDemosOwn()
    {
        var declared = Directory.EnumerateFiles(Root, "*.cs", SearchOption.AllDirectories).Select(file => file.Replace('\\', '/'))
            .Where(file => file.StartsWith(Root + "/packages/", StringComparison.Ordinal) || file.StartsWith(Root + "/sources/", StringComparison.Ordinal))
            .Where(file => !file.Contains("/obj/", StringComparison.Ordinal))
            .SelectMany(file => Label().Matches(File.ReadAllText(file)))
            .Select(match => (Plain(match.Groups[1]), Plain(match.Groups[2]), Plain(match.Groups[3]))).ToHashSet();
        var taxonomy = File.ReadAllText(Path.Combine(Root, "packages/Module/Migrations/015-taxonomy/Apply.sql"));

        var keys = English.Keys.Where(key => key.StartsWith(LabelPrefix, StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(keys);
        Assert.All(keys, key =>
        {
            var words = Words(key);
            if (!key.StartsWith(DomainPrefix, StringComparison.Ordinal))
            {
                Assert.Contains(words, declared);
                return;
            }

            var domain = Sql(key[DomainPrefix.Length..]);
            Assert.Matches($"\\({Regex.Escape(domain)}, (NULL|'[^']*'), \\d, {Regex.Escape(Sql(words.English))},", taxonomy);
            Assert.Contains($"({domain}, {Sql(words.Russian)}, {Sql(words.Uzbek)})", taxonomy, StringComparison.Ordinal);
        });
    }

    private static (string English, string Russian, string Uzbek) Words(string key) => (English[key], Russian[key], Uzbek[key]);

    private static string Sql(string text) => $"'{text.Replace("'", "''", StringComparison.Ordinal)}'";

    private static string Plain(Group literal) => Regex.Unescape(literal.Value);

    private static Dictionary<string, string> Demo(string language)
    {
        var file = Path.Combine(Root, $"../scfd.frontend-services/apps/web/src/application/language/texts/{language}Demo.ts");
        return Entry().Matches(File.ReadAllText(file)).ToDictionary(
            entry => entry.Groups["key"].Value,
            entry => Plain(entry.Groups["single"].Success ? entry.Groups["single"] : entry.Groups["double"]), StringComparer.Ordinal);
    }

    [GeneratedRegex("""^\s*'?(?<key>[\w.@/-]+)'?:\s*(?:'(?<single>(?:[^'\\]|\\.)*)'|"(?<double>(?:[^"\\]|\\.)*)"),$""", RegexOptions.Multiline)]
    private static partial Regex Entry();

    [GeneratedRegex("""Text\.Of\(\s*"((?:[^"\\]|\\.)*)",\s*ru:\s*"((?:[^"\\]|\\.)*)",\s*uz:\s*"((?:[^"\\]|\\.)*)"\)""")]
    private static partial Regex Label();
}
