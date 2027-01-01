using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using Xunit.Abstractions;

namespace Scfd.Tests.Unit.Serialization;

/// <summary>Every answer schema SCFD hands to the AI module stays inside its models' structured output limits.</summary>
/// <remarks>A new code-owned schema joins this list. The limits: <c>engineering/development/extraction.md</c>.</remarks>
public sealed class OutputSchemaLimitsTests(ITestOutputHelper output)
{
    private const int MaxUnions = 16;
    private const int MaxOptional = 24;

    [Theory]
    [InlineData("extract-event")]
    [InlineData("extract-listing")]
    [InlineData("post-tags")]
    [InlineData("harvest-search-answer")]
    [InlineData("harvest-search-rank")]
    [InlineData("olx-rental-terms")]
    public void OutputSchema_ShouldStayInsideTheStructuredOutputLimits(string useCase)
    {
        var count = new SchemaCount();
        Walk(JsonNode.Parse(SchemaOf(useCase)), "$", count);
        output.WriteLine($"{useCase}: {count.Unions.Count} unions, {count.Optional.Count} optional");

        count.Unions.Should().HaveCountLessThanOrEqualTo(MaxUnions, "a member with anyOf or a type array is a union");
        count.Optional.Should().HaveCountLessThanOrEqualTo(MaxOptional, "a member outside required is optional");
        count.Misplaced.Should().BeEmpty("an optional member before a required one can get lost");
    }

    private static string SchemaOf(string useCase)
    {
        return useCase switch
        {
            "extract-event" => PostExtractionDefinitions.EventSchema,
            "extract-listing" => PostExtractionDefinitions.ListingSchema,
            "post-tags" => PostTagsDefinition.OutputSchema,
            "harvest-search-answer" => PostSearchPrompt.Schema,
            "harvest-search-rank" => PostSearchPrompt.RankSchema,
            "olx-rental-terms" => RentalTermsDefinition.OutputSchema,
            _ => throw new ArgumentOutOfRangeException(nameof(useCase)),
        };
    }

    private static void Walk(
        JsonNode? node,
        string path,
        SchemaCount count)
    {
        if (node is not JsonObject schema)
            return;

        schema.ContainsKey("$ref").Should().BeFalse("a reference would hide members from this count, at {0}", path);
        if (schema.ContainsKey("anyOf") || schema["type"] is JsonArray)
            count.Unions.Add(path);

        if (schema["properties"] is JsonObject properties)
        {
            var required = (schema["required"] as JsonArray ?? []).Select(name => name!.GetValue<string>()).ToHashSet();
            string? optional = null;
            foreach (var (name, member) in properties)
            {
                if (!required.Contains(name))
                {
                    count.Optional.Add($"{path}.{name}");
                    optional ??= name;
                }
                else if (optional is not null)
                    count.Misplaced.Add($"{path}.{optional} before {name}");

                Walk(member, $"{path}.{name}", count);
            }
        }

        Walk(schema["items"], path + "[]", count);
        Walk(schema["additionalProperties"], path + ".*", count);
        foreach (var branch in schema["anyOf"] as JsonArray ?? [])
            Walk(branch, path + "|", count);
    }

    private sealed class SchemaCount
    {
        internal List<string> Unions { get; } = [];

        internal List<string> Optional { get; } = [];

        internal List<string> Misplaced { get; } = [];
    }
}
