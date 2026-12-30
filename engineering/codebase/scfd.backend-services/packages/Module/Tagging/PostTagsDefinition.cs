using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Describes the <see cref="PostTagsConstants.UseCase"/> use case: its schema and variables.</summary>
/// <remarks>Described in <c>engineering/development/post-tags.md</c> § Register the prompt.</remarks>
public static class PostTagsDefinition
{
    /// <summary>The user and system template variables the pass supplies, by name.</summary>
    public static IReadOnlyList<string> Variables { get; } =
        ["title", "text", "sourceCategory", "language", "dates", "place", "postedAt", "taxonomy"];

    internal static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    // Declared after Wire: static initializers run in text order.
    private static readonly AnswerNormalizer Normalizer = new(Wire);

    private static readonly JsonSerializerOptions Answers = StrictEnumConverter.ReadCopy(Wire);

    /// <summary>The JSON schema every answer must match, as the use case registry stores it.</summary>
    public static string OutputSchema { get; } = BuildSchema();

    /// <summary>Reads a normalized answer, or null when it still mismatches the schema.</summary>
    internal static PostTagsAnswer? Parse(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
            return null;

        try
        {
            return JsonSerializer.Deserialize<PostTagsAnswer>(Normalizer.Normalize(output, typeof(PostTagsAnswer)), Answers);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string BuildSchema()
    {
        var options = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };
        return Wire.GetJsonSchemaAsNode(typeof(PostTagsAnswer), options).AsObject().ToJsonString();
    }
}

/// <summary>Represents the tags extracted from a post.</summary>
internal sealed record PostTagsAnswer(
    PostSubjectType SubjectType,
    IReadOnlyList<PostTagsDomain> Domains,
    IReadOnlyList<string> Topics,
    string About,
    PostTimeframeType TimeframeType,
    int Items,
    string Language,
    double Confidence,
    string TitleEn,
    IReadOnlyList<PostTagsFlag> Flags);

/// <summary>Represents a taxonomy node the answer chose, and whether it is the post's primary domain.</summary>
internal sealed record PostTagsDomain(string Node, bool Primary);

/// <summary>Represents an unsure field: why, and the value the model would add when it fits.</summary>
internal sealed record PostTagsFlag(
    string Field,
    string Reason,
    string? Proposed);
