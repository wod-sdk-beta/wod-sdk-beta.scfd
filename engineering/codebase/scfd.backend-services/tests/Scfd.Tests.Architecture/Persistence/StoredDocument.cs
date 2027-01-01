using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using WoD.Sdk.Beta.Be.Foundation.Serialization;

namespace Scfd.Tests.Architecture.Persistence;

/// <summary>Represents a document a jsonb column of <c>scfd</c> holds, and the member names it is read by.</summary>
/// <param name="Name">The column, then the part of its document when one type does not cover it.</param>
internal sealed record StoredDocument(string Name)
{
    /// <summary>Gets the type the document is read with; null when no type reads it.</summary>
    internal Type? Type { get; init; }

    /// <summary>Gets the options the document is read with.</summary>
    internal JsonSerializerOptions Options { get; init; } = JsonOptionsConstants.Default;

    /// <summary>Gets the JSON Schema that names the members, for a document no type here can read.</summary>
    internal JsonElement? Schema { get; init; }

    /// <summary>Gets a written document that names the members, for one no type declares.</summary>
    internal JsonElement? Sample { get; init; }

    /// <summary>Gets the document whose member names this one repeats, as its keys or in its parts.</summary>
    internal string? RepeatsNamesOf { get; init; }

    /// <summary>Gets why no member names are listed.</summary>
    internal string? Untyped { get; init; }

    /// <summary>Lists the document's member names, one line for each, as <c>column: path[].member</c>.</summary>
    /// <param name="documents">Every stored document; a nested one is named instead of listed again.</param>
    internal IEnumerable<string> Members(IReadOnlyList<StoredDocument> documents)
    {
        IEnumerable<string> paths = [];
        if (Untyped is not null)
            paths = [$"({Untyped})"];
        else if (Type is not null)
            paths = Walk(Type, "", documents, []);
        else if (Schema is { } schema)
            paths = Walk(schema, schema, "");
        else if (Sample is { } sample)
            paths = Walk(sample, "");
        if (RepeatsNamesOf is not null)
            paths = paths.Prepend($"* = {RepeatsNamesOf}");

        return paths.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(path => $"{Name}: {path}");
    }

    private IEnumerable<string> Walk(
        Type type,
        string path,
        IReadOnlyList<StoredDocument> documents,
        Type[] parents)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (documents.FirstOrDefault(document => document.Type == type) is { } known && known != this)
            return [path.Length == 0 ? $"= {known.Name}" : $"{path} = {known.Name}"];
        if (parents.Contains(type))
            return [];

        var info = TypeInfo(type);
        return info.Kind switch
        {
            JsonTypeInfoKind.Enumerable => Walk(info.ElementType!, $"{path}[]", documents, parents),
            JsonTypeInfoKind.Dictionary => Walk(info.ElementType!, $"{path}{{}}", documents, parents),
            JsonTypeInfoKind.Object => info.Properties.Where(member => !member.IsExtensionData && !IsNeverWritten(member)).SelectMany(member =>
                Walk(member.PropertyType, Join(path, member.Name), documents, [.. parents, type]).Prepend(Join(path, member.Name))),
            _ => [],
        };
    }

    /// <summary>Tells whether no JSON holds a member: it is ignored always, not only while it is null.</summary>
    private static bool IsNeverWritten(JsonPropertyInfo member)
    {
        return member.AttributeProvider?
            .GetCustomAttributes(typeof(JsonIgnoreAttribute), true) is [JsonIgnoreAttribute { Condition: JsonIgnoreCondition.Always }];
    }

    /// <summary>Lists the names a written document holds below a path; an empty part would hide the names under it.</summary>
    private static IEnumerable<string> Walk(JsonElement value, string path)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Object => value.EnumerateObject().SelectMany(member =>
                Walk(member.Value, Join(path, member.Name)).Prepend(Join(path, member.Name))),
            JsonValueKind.Array when value.GetArrayLength() > 0 => value.EnumerateArray().SelectMany(item => Walk(item, $"{path}[]")),
            JsonValueKind.Array or JsonValueKind.Null => throw new InvalidOperationException($"The sample leaves {path} empty; fill it."),
            _ => [],
        };
    }

    private JsonTypeInfo TypeInfo(Type type)
    {
        return Options.TypeInfoResolver is not null
            ? Options.GetTypeInfo(type)
            : new JsonSerializerOptions(Options) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() }
                .GetTypeInfo(type);
    }

    /// <summary>Lists the names a JSON Schema declares below a path.</summary>
    private static IEnumerable<string> Walk(
        JsonElement root,
        JsonElement schema,
        string path)
    {
        if (schema.ValueKind != JsonValueKind.Object)
            yield break;
        if (schema.TryGetProperty("$ref", out var reference))
            foreach (string name in Walk(root, Resolve(root, reference.GetString()!), path))
                yield return name;
        if (schema.TryGetProperty("items", out var items))
            foreach (string name in Walk(root, items, $"{path}[]"))
                yield return name;
        if (schema.TryGetProperty("additionalProperties", out var values))
            foreach (string name in Walk(root, values, $"{path}{{}}"))
                yield return name;
        if (!schema.TryGetProperty("properties", out var properties))
            yield break;
        foreach (var member in properties.EnumerateObject())
        {
            yield return Join(path, member.Name);
            foreach (string name in Walk(root, member.Value, Join(path, member.Name)))
                yield return name;
        }
    }

    private static JsonElement Resolve(JsonElement root, string reference)
    {
        return reference.Split('/').Skip(1).Aggregate(root, (node, step) => node.GetProperty(step));
    }

    private static string Join(string path, string name)
    {
        return path.Length == 0 ? name : $"{path}.{name}";
    }
}
