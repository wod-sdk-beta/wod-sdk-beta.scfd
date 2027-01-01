using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Represents a checked answer: the answer as stored, its relation role and its flags.</summary>
internal sealed record ValidatedExtraction(
    JsonElement Answer,
    string Role,
    IReadOnlyList<PostTagsFlag> Flags);

/// <summary>Checks an extraction answer against the text the model read before anything is stored.</summary>
/// <remarks>Described in <c>engineering/development/extraction.md</c>.</remarks>
internal static partial class PostExtractionValidation
{
    internal const int MaxFlags = 20;
    internal const int MaxLandmarks = 10;
    internal const int MaxEvidence = 300;
    internal const string QuoteNotFound = "the quote is not in the post";
    internal const string QuoteTooLong = "the quote is longer than 300 characters";
    internal const string AmountNotQuoted = "the quote does not state the amount";
    internal const string DateNotQuoted = "the quote does not state the date";
    internal const string BadDate = "the date does not match its precision";
    internal const string ContactRemoved = "a contact was removed";
    internal const string ChoseUnsure = "the model chose unsure";
    private const string InvalidLanguage = "the language tag is invalid or unspecified";

    /// <summary>Whether <paramref name="value"/> is an ISO date at <paramref name="precision"/>.</summary>
    internal static bool IsDate(string? value, DatePrecisionLevel precision)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string[] formats = precision switch
        {
            DatePrecisionLevel.Year => ["yyyy"],
            DatePrecisionLevel.Month => ["yyyy-MM"],
            DatePrecisionLevel.Day => ["yyyy-MM-dd"],
            _ => ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
        };
        return DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            && parsed.Year is >= 1900 and <= 2100;
    }

    /// <summary>Whether a text holds a contact: a phone, an email, a handle or a messenger link.</summary>
    internal static bool HasContact(string value)
    {
        return ContactScrub.ApplyToNames(value) != value
            || Phone().Matches(value).Any(match => match.Value.Count(char.IsAsciiDigit) >= 9);
    }

    /// <summary>Replaces each <see cref="HasContact"/> contact of <paramref name="value"/> with <c>…</c>.</summary>
    /// <remarks>For a text a person reads whole, where <c>Text</c> drops the whole value instead.</remarks>
    internal static string Scrub(string value)
    {
        return Phone().Replace(ContactScrub.ApplyToNames(value),
            match => match.Value.Count(char.IsAsciiDigit) >= 9 ? ContactScrub.Removed : match.Value);
    }

    private static List<PostTagsFlag> ModelFlags(IReadOnlyList<PostTagsFlag>? flags)
    {
        var list = new List<PostTagsFlag>();
        foreach (var flag in flags ?? [])
            if (!string.IsNullOrWhiteSpace(flag?.Field) && list.Count < MaxFlags)
                list.Add(new(Clip(ContactScrub.Apply(flag.Field.Trim()), 40)!, Clip(ContactScrub.Apply(flag.Reason?.Trim()), 200) ?? "",
                    Clip(ContactScrub.Apply(flag.Proposed?.Trim()), 120)));

        return list;
    }

    private static void Unsure(
        bool unsure,
        string field,
        List<PostTagsFlag> flags)
    {
        if (unsure && !flags.Any(flag => flag.Field == field || flag.Field.StartsWith(field + ".", StringComparison.Ordinal)))
            flags.Add(new(field, ChoseUnsure, null));
    }

    private static string? Evidence(
        string? quote,
        ExtractionCorpus corpus,
        string field,
        List<PostTagsFlag> flags)
    {
        if (quote is { Length: > MaxEvidence })
        {
            flags.Add(new(field, QuoteTooLong, null));
            return null;
        }
        if (RentalTermEvidence.IsQuoted(quote, corpus.Text, corpus.Visible)
            || corpus.Structured.Any(render => RentalTermEvidence.IsQuoted(quote, render, render.Length)))
            return quote;

        flags.Add(new(field, QuoteNotFound, null));
        return null;
    }

    /// <summary>Whether a stated date is backed by its quote or by the source's own <c>dates</c>.</summary>
    private static bool IsDateQuoted(
        string quote,
        string value,
        string? end,
        DatePrecisionLevel precision,
        ExtractionCorpus corpus)
    {
        return RentalTermEvidence.HasStatedDate(quote, value, precision)
            || (end is not null && RentalTermEvidence.HasStatedDate(quote, end, precision))
            || (corpus.Dates is { } dates && (RentalTermEvidence.IsQuoted(value, dates, dates.Length)
                || (end is not null && RentalTermEvidence.IsQuoted(end, dates, dates.Length))));
    }

    private static string? Price(
        decimal? amount,
        string? quote,
        ExtractionCorpus corpus,
        string field,
        List<PostTagsFlag> flags)
    {
        if (Evidence(quote, corpus, field, flags) is not { } evidence)
            return null;
        if (amount is { } value && (value < 0 || !RentalTermEvidence.HasStatedAmount(evidence, value)))
        {
            flags.Add(new(field, AmountNotQuoted, value.ToString(CultureInfo.InvariantCulture)));
            return null;
        }

        return evidence;
    }

    private static SubjectRelation Relation(SubjectRelation? relation, List<PostTagsFlag> flags)
    {
        relation ??= new(SubjectRoleType.Unsure, [], null);
        Unsure(relation.RoleType == SubjectRoleType.Unsure, "relation.roleType", flags);

        if (relation.RoleType != SubjectRoleType.Update)
            return relation with { Updates = [], Status = null };

        var updates = (relation.Updates ?? []).Distinct().ToList();
        if (relation.Status is not null && !updates.Contains(SubjectPostUpdateType.Status))
            updates.Add(SubjectPostUpdateType.Status);
        if (updates.Contains(SubjectPostUpdateType.Status) && relation.Status is null)
            flags.Add(new("relation.status", "a status change without its status", null));
        Unsure(updates.Contains(SubjectPostUpdateType.Unsure), "relation.changes", flags);
        return relation with { Updates = updates };
    }

    private static string? Text(
        string? value,
        int max,
        string field,
        List<PostTagsFlag> flags)
    {
        string? text = Clip(value?.Trim(), max);

        if (string.IsNullOrEmpty(text))
            return null;
        if (!HasContact(text))
            return text;

        if (!flags.Any(flag => flag.Field == "contacts" && flag.Proposed == field))
            flags.Add(new("contacts", ContactRemoved, field));

        return null;
    }

    private static bool IsUnder(string? node, string key)
    {
        return node is not null && PostExtractionDemand.IsAtOrUnder(node, key);
    }

    private static string Name(SubjectRoleType role)
    {
        return role.ToString().ToLowerInvariant();
    }

    private static string? Clip(string? value, int max)
    {
        return value is null ? null : TextExtensions.Cut(value, max);
    }

    [GeneratedRegex(@"[+\d][\d\s\-().]{7,}\d", RegexOptions.CultureInvariant)]
    private static partial Regex Phone();
}
