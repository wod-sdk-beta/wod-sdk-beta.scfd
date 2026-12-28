using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace WoD.Sdk.Beta.Be.Ai.Answers;

/// <summary>Repairs a model's answer before a strict read: the values outside a list the model was given.</summary>
/// <remarks>It judges enum values and property names only; a wrong JSON type is left for the read to reject.</remarks>
public sealed class AnswerRepairer
{
    private static readonly IReadOnlyDictionary<string, string> NoAliases = new Dictionary<string, string>();

    private readonly JsonSerializerOptions _wire;
    private readonly AnswerRepairOptions _options;
    private readonly ConcurrentDictionary<Type, AnswerChoices> _choices = new();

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
        // Built now, so a wrong alias fails here and not inside a repair.
        foreach (var type in options.Aliases.Keys)
            _choices[type] = BuildChoices(type);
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

        try
        {
            VisitObject(answer, _wire.GetTypeInfo(type), "", pass);
        }
        catch (ArgumentException)
        {
            // The tree finds a repeated property name when its object is first opened.
            pass.IsRejected = true;
        }

        var status = pass.IsRejected ? AnswerRepairStatus.Rejected
            : pass.IsChanged || pass.Repairs.Count > 0 ? AnswerRepairStatus.Repaired : AnswerRepairStatus.Accepted;
        return new AnswerRepairResult(status, pass.Repairs);
    }

    private void VisitObject(JsonObject node, JsonTypeInfo info, string path, Pass pass)
    {
        foreach (var (name, value) in node.ToArray())
        {
            string field = path.Length == 0 ? name : $"{path}.{name}";
            var property = info.Properties.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));

            if (property is null)
            {
                node.Remove(name);
                pass.Repairs.Add(new(field, AnswerRepairType.UnknownProperty, null));
            }
            else if (value is not null)
                VisitProperty(node, name, value, property.PropertyType, field, pass);
        }

        if (!_options.OptionalMembers.TryGetValue(info.Type, out var optional))
            return;

        foreach (var name in optional)
            if (node.TryAdd(name, null))
                pass.IsChanged = true;
    }

    private void VisitProperty(JsonObject owner, string name, JsonNode value, Type declared, string field, Pass pass)
    {
        var type = Nullable.GetUnderlyingType(declared) ?? declared;

        if (type.IsEnum)
        {
            if (TextOf(value) is { } text)
                VisitChoice(owner, name, text, type, isNullable: type != declared, field, pass);
            return;
        }

        var info = _wire.GetTypeInfo(type);
        if (info.Kind == JsonTypeInfoKind.Object && value is JsonObject child)
            VisitObject(child, info, field, pass);
        else if (info.Kind == JsonTypeInfoKind.Enumerable && value is JsonArray list && ElementOf(type) is { } element)
            VisitList(list, element, field, pass);
    }

    private void VisitChoice(JsonObject owner, string name, string text, Type type, bool isNullable, string field, Pass pass)
    {
        var choices = ChoicesOf(type);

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

    private void VisitList(JsonArray list, Type declared, string path, Pass pass)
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

    private void VisitChoiceList(JsonArray list, Type type, string path, Pass pass)
    {
        var texts = list.Select(TextOf).ToArray();

        // An item of a wrong JSON type: the read rejects the answer.
        if (texts.Contains(null))
            return;

        var choices = ChoicesOf(type);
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
    private static string? TextOf(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private AnswerChoices ChoicesOf(Type type) => _choices.GetOrAdd(type, BuildChoices);

    private AnswerChoices BuildChoices(Type type)
    {
        // The converter owns the wire name: naming policy and [JsonStringEnumMemberName] included.
        var names = Enum.GetValues(type).Cast<object>()
            .Select(member => (Member: member.ToString()!, Wire: JsonSerializer.SerializeToElement(member, type, _wire).GetString()!)).ToArray();
        string? fallback = _options.FallbackNames
            .Select(name => names.FirstOrDefault(member => string.Equals(member.Member, name, StringComparison.OrdinalIgnoreCase)).Wire)
            .FirstOrDefault(wire => wire is not null);
        return new AnswerChoices([.. names.Select(member => member.Wire)], _options.Aliases.GetValueOrDefault(type, NoAliases), fallback);
    }

    private static Type? ElementOf(Type list) =>
        list.IsArray ? list.GetElementType() : list.IsGenericType && list.GetGenericArguments() is [var only] ? only : null;

    private sealed class Pass
    {
        internal bool IsChanged { get; set; }

        internal bool IsRejected { get; set; }

        internal List<AnswerRepairModel> Repairs { get; } = [];
    }
}
