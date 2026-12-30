using System.Reflection;
using System.Text.RegularExpressions;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace Scfd.Tests.Architecture.Errors;

/// <summary>A sentence a run keeps comes from a declared text, and its row keeps the key beside it.</summary>
/// <remarks>Described in <c>packages/Abstractions/Errors/errors.md</c>.</remarks>
public sealed partial class SentenceTests
{
    private const string UnmovedFile = "UnmovedSentences.txt";

    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>The types that keep a text from outside, how many times, and what it is.</summary>
    private static readonly (string Type, int Count, string Reason)[] Outside =
    [
        ("WoD.Sdk.Beta.Be.Scfd.Module.Engine.StepTrace", 1, "an exception's type name"),
        ("WoD.Sdk.Beta.Be.Scfd.Module.Engine.WorkExecutor", 1, "an outcome's name"),
        ("WoD.Sdk.Beta.Be.Scfd.Module.Readers.GenericStepBroker", 1, "an outcome's name"),
        ("WoD.Sdk.Beta.Be.ScfdAdapters.Instagram.IInstagramMediaBroker", 1, "an outcome's name"),
        ("WoD.Sdk.Beta.Be.ScfdAdapters.Instagram.InstagramMediaBroker", 3, "an outcome's name, and what the provider says"),
        ("WoD.Sdk.Beta.Be.Scfd.Collection.Fetching.HostReplyService", 1, "a challenge's evidence code"),
        ("WoD.Sdk.Beta.Be.Scfd.Collection.Fetching.SourceFetchHandler", 1, "a challenge's evidence code"),
        ("WoD.Sdk.Beta.Be.Scfd.Collection.Testing.FakePageFetcher", 1, "a scripted answer, read by tests"),
        ("WoD.Sdk.Beta.Be.Scfd.Testing.Runs.RunBrokerConformance", 1, "the sentence a client reads back from JSON"),
        ("WoD.Sdk.Beta.Be.Scfd.Module.Persistence.StoredSentence", 1, "a stored row whose arguments do not read"),
    ];

    [Fact]
    public void Sentences_ShouldComeFromADeclaredText_UnlessTheirTypeIsListed()
    {
        // A scan that misses the string it is shown would pass everything.
        Assert.Equal(2, FromStrings([typeof(SentenceTests).Assembly])[typeof(SentenceTests).FullName!]);

        var found = FromStrings(SolutionAssemblies.Read());
        var listed = File.ReadAllLines(Path.Combine(SolutionAssemblies.SolutionFolder(), "tests/Scfd.Tests.Architecture/Errors", UnmovedFile))
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(' '))
            .ToDictionary(line => line[0], line => int.Parse(line[1], System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
        var outside = Outside.ToDictionary(type => type.Type, type => type.Count, StringComparer.Ordinal);

        var failures = found.Keys.Union(listed.Keys).Union(outside.Keys).Order(StringComparer.Ordinal)
            .Select(type => (Type: type, Found: found.GetValueOrDefault(type), Allowed: listed.GetValueOrDefault(type) + outside.GetValueOrDefault(type)))
            .Where(type => type.Found != type.Allowed)
            .Select(type => type.Found > type.Allowed
                ? $"{type.Type} keeps {type.Found} sentences from a string, {type.Allowed} are listed: declare the text and keep its ToText (errors.md)."
                : $"{type.Type} keeps {type.Found} sentences from a string, {type.Allowed} are listed: lower {UnmovedFile} or Outside, or drop the line at 0.")
            .ToList();

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Statements_ShouldWriteTheKeyAndTheArguments_WhereverTheyWriteTheMessage()
    {
        var statements = SolutionAssemblies.Read().SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => MethodsOf(type).SelectMany(method => MethodBodies.Operands(method).OfType<string>())
                .SelectMany(text => MessageWrites().Matches(text)).Select(statement => (Type: OwnerOf(type), Sql: statement.Value)))
            .ToList();

        Assert.True(statements.Count > 5, "no statement writes a run's message");
        var failures = statements.Where(statement => !IsWhole(statement.Sql)).Select(statement => $"{statement.Type} writes a message without its key:\n{statement.Sql}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Theory]
    [InlineData("UPDATE scfd.runs SET message=@message WHERE id=@id", 1, false)]
    [InlineData("UPDATE scfd.runs SET status='paused',message = @message,message_key=@key,message_args=NULL WHERE id=@id; SELECT 1", 1, true)]
    [InlineData("INSERT INTO scfd.step_attempts(run_id,outcome,message) VALUES (@run,@outcome,@message)", 1, false)]
    [InlineData("INSERT INTO scfd.step_attempts(run_id,message,message_key,message_args) VALUES (@run,@message,@key,@args)", 1, true)]
    [InlineData("UPDATE scfd.runs SET status='paused' WHERE id=@id; UPDATE scfd.work_item SET last_error=@message", 0, true)]
    [InlineData("SELECT message FROM scfd.runs", 0, true)]
    public void MessageWrites_ShouldFindTheStatementsThatWriteAMessage(
        string sql,
        int found,
        bool whole)
    {
        var writes = MessageWrites().Matches(sql);

        Assert.Equal(found, writes.Count);
        Assert.All(writes, write => Assert.Equal(whole, IsWhole(write.Value)));
    }

    /// <summary>Counts by type where a string becomes a sentence without a key.</summary>
    private static Dictionary<string, int> FromStrings(IEnumerable<Assembly> assemblies) => assemblies.SelectMany(assembly => assembly.GetTypes())
        .SelectMany(type => MethodsOf(type).SelectMany(MethodBodies.Operands).OfType<MethodBase>()
            .Where(called => called.DeclaringType == typeof(LocalizableText) && called.Name is "op_Implicit" or ".ctor" && called.GetParameters().Length == 1)
            .Select(_ => OwnerOf(type)))
        .CountBy(type => type, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);

    private static IEnumerable<MethodBase> MethodsOf(Type type) => type.GetMethods(Declared).Concat<MethodBase>(type.GetConstructors(Declared));

    // A lambda and an async method live in types of their own inside the one that wrote them.
    private static string OwnerOf(Type type)
    {
        while (type.DeclaringType is { } outer)
            type = outer;

        return type.FullName!;
    }

    private static bool IsWhole(string sql) => sql.Contains("message_key", StringComparison.Ordinal) && sql.Contains("message_args", StringComparison.Ordinal);

    /// <summary>Matches one statement that sets <c>message</c> of a run or of an attempt.</summary>
    [GeneratedRegex(@"UPDATE\s+scfd\.(?:runs|step_attempts)\b[^;]*?\bmessage\s*=[^;]*|INSERT\s+INTO\s+scfd\.(?:runs|step_attempts)\s*\([^)]*\bmessage\b[^;]*")]
    private static partial Regex MessageWrites();

    private static class Sample
    {
        internal static LocalizableText? Of(string text) => text;

        internal static async Task<LocalizableText> LaterAsync(string text) => await Task.FromResult(new LocalizableText(text));
    }
}
