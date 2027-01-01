using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoD.Sdk.Beta.Be.Ai.Answers;

/// <summary>Repairs a model's answer before a strict read: the values outside a list the model was given.</summary>
/// <remarks>It judges enum values and property names only; a wrong JSON type is left for the read to reject.</remarks>
public sealed class AnswerRepairer
{
    private static readonly IReadOnlyDictionary<string, string> NoAliases = new Dictionary<string, string>();

    private readonly JsonSerializerOptions _wire;
    private readonly AnswerRepairOptions _options;
    private readonly StringComparison _names;
    private readonly ConcurrentDictionary<(Type Type, JsonConverter? Converter), AnswerChoices?> _choices = new();

    /// <summary>Creates the repair for answers of one wire form.</summary>
    /// <param name="wire">The options the answer is read with; they give each enum value and property its name.</param>
    /// <param name="options">What the repair may do.</param>
    /// <exception cref="ArgumentException">An alias means a value its enum does not have.</exception>
    public AnswerRepairer(JsonSerializerOptions wire, AnswerRepairOptions options)
    {
        ArgumentNullException.ThrowIfNull(wire);
        ArgumentNullException.ThrowIfNull(options);

        // As a first read would: options with no resolver yet get the default one.
        wire.MakeReadOnly(populateMissingResolver: true);
        _wire = wire;
        _options = options;
        _names = wire.PropertyNameCaseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        // Built now, so a wrong alias fails here and not inside a repair.
        foreach (var type in options.Aliases.Keys)
            _choices[(type, null)] = BuildChoices(type, converter: null);
    }

    /// <summary>Repairs an answer in place.</summary>
    /// <param name="answer">The answer; after a rejection it may be partly changed.</param>
    /// <param name="type">The record type the answer is read as.</param>
    /// <returns>Whether the answer can be read now, and what was lost on the way.</returns>
    public AnswerRepairResult Repair(JsonObject answer, Type type)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(type);

        var pass = new Pass();
        VisitObject(answer, _wire.GetTypeInfo(type), "", pass);

        var status = pass.IsRejected ? AnswerRepairStatus.Rejected
            : pass.IsChanged || pass.Repairs.Count > 0 ? AnswerRepairStatus.Repaired : AnswerRepairStatus.Accepted;
        return new AnswerRepairResult(status, pass.Repairs);
    }

    private void VisitObject(
        JsonObject node,
        JsonTypeInfo info,
        string path,
        Pass pass)
    {
        KeyValuePair<string, JsonNode?>[] members;

        try
        {
            members = node.ToArray();
        }
        catch (ArgumentException)
        {
            // The tree finds a repeated property name when its object is first opened.
            pass.IsRejected = true;
            return;
        }

        // The type cannot name a subtype's properties, nor those its extension data collects.
        bool isOpen = info.PolymorphismOptions is not null || info.Properties.Any(candidate => candidate.IsExtensionData);

        foreach (var (name, value) in members)
        {
            string field = path.Length == 0 ? name : $"{path}.{name}";
            var property = info.Properties.FirstOrDefault(candidate => string.Equals(candidate.Name, name, _names));

            if (property is not null)
            {
                if (value is not null)
                    VisitProperty(node, name, value, property, field, pass);
            }
            else if (!isOpen)
            {
                node.Remove(name);
                pass.Repairs.Add(new(field, AnswerRepairType.UnknownProperty, null));
            }
        }

        if (!_options.OptionalMembers.TryGetValue(info.Type, out var optional))
            return;

        foreach (var name in optional)
            if (!node.Any(member => string.Equals(member.Key, name, _names)))
            {
                node[name] = null;
                pass.IsChanged = true;
            }
    }

    private void VisitProperty(
        JsonObject owner,
        string name,
        JsonNode value,
        JsonPropertyInfo property,
        string field,
        Pass pass)
    {
        var declared = property.PropertyType;
        var type = Nullable.GetUnderlyingType(declared) ?? declared;

        if (type.IsEnum)
        {
            if (TextOf(value) is { } text && ChoicesOf(type, property.CustomConverter) is { } choices)
                VisitChoice(owner, name, text, choices, isNullable: type != declared, field, pass);
            return;
        }

        // The property's own converter gives its value any shape.
        if (property.CustomConverter is not null)
            return;

        var info = _wire.GetTypeInfo(type);
        if (info.Kind == JsonTypeInfoKind.Object && value is JsonObject child)
            VisitObject(child, info, field, pass);
        else if (info.Kind == JsonTypeInfoKind.Enumerable && value is JsonArray list && ElementOf(type) is { } element)
            VisitList(list, element, field, pass);
    }

    private void VisitChoice(
        JsonObject owner,
        string name,
        string text,
        AnswerChoices choices,
        bool isNullable,
        string field,
        Pass pass)
    {
        if (choices.Match(text) is { } match)
        {
            if (!string.Equals(match, text, StringComparison.Ordinal))
            {
                owner[name] = match;
                pass.IsChanged = true;
            }
            return;
        }

        pass.Repairs.Add(new(field, AnswerRepairType.OutsideChoices, text));
        if (_options.UnplacedMethod == UnplacedValueMethod.Drop && (choices.Fallback is not null || isNullable))
            owner[name] = choices.Fallback;
        else if (_options.UnplacedMethod != UnplacedValueMethod.Keep)
            pass.IsRejected = true;
    }

    private void VisitList(
        JsonArray list,
        Type declared,
        string path,
        Pass pass)
    {
        var type = Nullable.GetUnderlyingType(declared) ?? declared;

        if (type.IsEnum)
        {
            VisitChoiceList(list, type, path, pass);
            return;
        }

        var info = _wire.GetTypeInfo(type);

        if (info.Kind != JsonTypeInfoKind.Object)
            return;

        for (int index = 0; index < list.Count; index++)
            if (list[index] is JsonObject item)
                VisitObject(item, info, $"{path}[{index}]", pass);
    }

    private void VisitChoiceList(
        JsonArray list,
        Type type,
        string path,
        Pass pass)
    {
        var texts = list.Select(TextOf).ToArray();

        // An item of a wrong JSON type: the read rejects the answer.
        if (texts.Contains(null) || ChoicesOf(type, converter: null) is not { } choices)
            return;

        var kept = new List<string>(texts.Length);
        for (int index = 0; index < texts.Length; index++)
        {
            string text = texts[index]!;
            string? value = choices.Match(text);

            if (value is null)
            {
                pass.Repairs.Add(new($"{path}[{index}]", AnswerRepairType.OutsideChoices, text));
                pass.IsRejected |= _options.UnplacedMethod == UnplacedValueMethod.Reject;
                value = _options.UnplacedMethod == UnplacedValueMethod.Keep ? text : null;
            }

            if (value is not null && !kept.Contains(value))
                kept.Add(value);
        }

        if (kept.SequenceEqual(texts))
            return;

        list.Clear();
        foreach (string value in kept)
            list.Add(value);
        pass.IsChanged = true;
    }

    /// <summary>Returns the text of a JSON string node, or null for any other node.</summary>
    private static string? TextOf(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue(out string? text) ? text : null;
    }

    private AnswerChoices? ChoicesOf(Type type, JsonConverter? converter)
    {
        return _choices.GetOrAdd((type, converter), key => BuildChoices(key.Type, key.Converter));
    }

    /// <summary>Lists an enum's values as the answer writes them; null when an answer is no single one of them.</summary>
    private AnswerChoices? BuildChoices(Type type, JsonConverter? converter)
    {
        var (wire, declared) = (_wire, type);
        if (converter is not null)
        {
            wire = new JsonSerializerOptions(_wire);
            wire.Converters.Insert(0, converter);
            // On a nullable property the framework wraps the converter, which then takes the nullable type only.
            declared = converter.CanConvert(type) ? type : typeof(Nullable<>).MakeGenericType(type);
        }

        // The converter owns the wire name: naming policy and [JsonStringEnumMemberName] included.
        var written = Enum.GetValues(type).Cast<object>()
            .Select(member => (Member: member.ToString()!, Wire: JsonSerializer.SerializeToElement(member, declared, wire))).ToArray();
        // A flags value is a list of names, and an enum with no string converter is a number.
        if (type.IsDefined(typeof(FlagsAttribute), inherit: false) || written.Any(member => member.Wire.ValueKind != JsonValueKind.String))
            return null;

        var names = written.Select(member => (member.Member, Wire: member.Wire.GetString()!)).ToArray();
        string? fallback = _options.FallbackNames
            .Select(name => names.FirstOrDefault(member => string.Equals(member.Member, name, StringComparison.OrdinalIgnoreCase)).Wire)
            .FirstOrDefault(name => name is not null);
        return new AnswerChoices([.. names.Select(member => member.Wire)], _options.Aliases.GetValueOrDefault(type, NoAliases), fallback);
    }

    private static Type? ElementOf(Type list)
    {
        return list.IsArray ? list.GetElementType() : list.IsGenericType && list.GetGenericArguments() is [var only] ? only : null;
    }

    private sealed class Pass
    {
        internal bool IsChanged { get; set; }

        internal bool IsRejected { get; set; }

        internal List<AnswerRepairModel> Repairs { get; } = [];
    }
}
