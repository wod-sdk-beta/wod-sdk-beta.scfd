using System.Text.Json;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Ai.Answers;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Repairs a model answer's JSON before the strict read, flagging every repair.</summary>
/// <remarks>Described in <c>engineering/development/extraction.md</c>.</remarks>
internal sealed class AnswerNormalizer(JsonSerializerOptions wire)
{
    internal const string OutsideList = "value outside the list";
    internal const string UnknownField = "unknown field";
    internal const string InvalidMinimumStay = "the minimum stay has no positive numeric count";
    internal const int MaxProposed = 40;

    private const string FlagsProperty = "flags";

    private readonly AnswerRepairer _repairer = new(wire, new AnswerRepairOptions
    {
        UnplacedMethod = UnplacedValueMethod.Drop,
        FallbackNames = ["Unsure", "Unknown"],
        OptionalMembers = PostExtractionDefinitions.OmittedWhenUnknown,
    });

    /// <summary>Returns the JSON to read as <paramref name="answer"/>, repaired when it needs it.</summary>
    /// <param name="output">The model's answer.</param>
    /// <param name="answer">The answer record type, read with the wire options.</param>
    internal string Normalize(string output, Type answer)
    {
        try
        {
            if (JsonNode.Parse(output) is not JsonObject root)
                return output;

            var flags = new List<JsonObject>();
            if (answer == typeof(ExtractListingAnswer) && ClearInvalidMinimumStay(root))
                flags.Add(Flag("rentalTerms.minimumStay", InvalidMinimumStay, null));
            var repair = _repairer.Repair(root, answer);

            // Nothing to change, or a value with no place in the answer: the strict read decides.
            if (repair.Status == AnswerRepairStatus.Rejected || (repair.Status == AnswerRepairStatus.Accepted && flags.Count == 0))
                return output;

            flags.AddRange(repair.Repairs.Select(part =>
                Flag(part.Field, part.Type == AnswerRepairType.UnknownProperty ? UnknownField : OutsideList, Proposed(part.Value))));
            if (flags.Count > 0)
                AddFlags(root, flags);

            return root.ToJsonString();
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            // Not JSON, or a repeated property name: the strict read decides.
            return output;
        }
    }

    /// <summary>Sets the minimum stay unknown when a claim has no positive count; false when none is wrong.</summary>
    private static bool ClearInvalidMinimumStay(JsonObject root)
    {
        if (root["rentalTerms"] is not JsonObject terms || terms["minimumStay"] is not JsonObject minimum
            || minimum["claims"] is not JsonArray claims)
            return false;

        foreach (var claim in claims)
        {
            if (claim is not JsonObject item || item["value"] is not JsonObject duration)
                continue;
            if (duration["count"] is JsonValue value && value.TryGetValue<decimal>(out var count) && count > 0)
                continue;

            minimum["status"] = "unknown";
            minimum["claims"] = new JsonArray();
            return true;
        }

        return false;
    }

    private static void AddFlags(JsonObject root, List<JsonObject> flags)
    {
        // Absent or of another type: the strict read rejects the answer for it, so there is nothing to carry.
        if (!root.TryGetPropertyValue(FlagsProperty, out var existing))
            return;

        if (existing is null)
            root[FlagsProperty] = existing = new JsonArray();
        if (existing is JsonArray list)
            foreach (var flag in flags)
                list.Add(flag);
    }

    private static JsonObject Flag(string field, string reason, string? proposed) =>
        new() { ["field"] = field, ["reason"] = reason, ["proposed"] = proposed };

    /// <summary>Clips a rejected value for its flag; a contact is never kept.</summary>
    private static string? Proposed(string? raw)
    {
        if (raw?.Trim() is not { Length: > 0 } text || PostExtractionValidation.HasContact(text))
            return null;

        return text.Length <= MaxProposed ? text : text[..(char.IsHighSurrogate(text[MaxProposed - 1]) ? MaxProposed - 1 : MaxProposed)];
    }
}
