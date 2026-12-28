using System.Text.Json;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

/// <summary>Represents one sample answer of a site and how a read of it must end.</summary>
/// <remarks>The folder's files are described in <c>sources/Collection.Testing/README.md</c>.</remarks>
public sealed record BlockerCase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Gets the blocker as <c>blockers.md</c> names it; <c>None</c> for a page that is no blocker.</summary>
    public required string Kind { get; init; }

    /// <summary>Gets the outcome the read must end with.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the kind of check the read must name, when there is one.</summary>
    public ChallengeType? ChallengeType { get; init; }

    /// <summary>Gets whether the whole host must pause; otherwise only the read itself ends.</summary>
    public required bool IsHostPaused { get; init; }

    /// <summary>Gets the wait the answer names, when it is longer than the first pause.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets the path that gives the answer, such as <c>/robots.txt</c>; null for the page itself.</summary>
    public string? Path { get; init; }

    /// <summary>Gets the connection's failure, for a case without an answer.</summary>
    public HttpRequestError? NetworkError { get; init; }

    /// <summary>Gets whether the configured route cannot be acquired, so nothing is sent.</summary>
    public bool IsRouteUnavailable { get; init; }

    /// <summary>Gets the raw HTTP answers in the order the site gives them; none for a failure.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> Answers { get; private init; } = [];

    /// <summary>Reads a case from its folder.</summary>
    /// <param name="folder">The folder with <c>expect.json</c> and, for an answer, <c>response.http</c>.</param>
    /// <returns>The case.</returns>
    public static BlockerCase Read(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        var expected = JsonSerializer.Deserialize<BlockerCase>(File.ReadAllText(System.IO.Path.Combine(folder, "expect.json")), Json)
            ?? throw new InvalidDataException($"'{folder}' expects nothing.");
        string answer = System.IO.Path.Combine(folder, "response.http");

        return File.Exists(answer)
            ? expected with { Answers = File.ReadAllText(answer).ReplaceLineEndings("\n").Split("\n###\n") }
            : expected;
    }
}
