using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Holds the parsing and the bounds of the subject reads' filter values.</summary>
public static partial class SubjectQueryRules
{
    /// <summary>Holds the longest allowed search text length.</summary>
    public const int MaxQueryLength = 300;

    /// <summary>Holds the earliest year a year filter takes.</summary>
    public const int MinYear = 1900;

    /// <summary>Holds the latest year a year filter takes.</summary>
    public const int MaxYear = 2200;

    /// <summary>Trims and lowercases a filter value; null when blank.</summary>
    /// <param name="value">The value as sent.</param>
    public static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();
    }

    /// <summary>Reads a query value as one of a set, ignoring case and outer spaces; a number is not a value.</summary>
    /// <param name="value">The value as sent; a blank one reads as no value.</param>
    /// <param name="read">The member named, or null.</param>
    /// <returns>False when the value names no member.</returns>
    public static bool TryRead<TEnum>(string? value, out TEnum? read) where TEnum : struct, Enum
    {
        read = null;

        if (Normalize(value) is not { } name) return true;

        foreach (var member in Enum.GetValues<TEnum>())
        {
            if (!string.Equals(member.ToString(), name, StringComparison.OrdinalIgnoreCase)) continue;

            read = member;
            return true;
        }

        return false;
    }

    /// <summary>Holds the role names a role filter takes, as the refusal lists them.</summary>
    public static string RoleNames { get; } = string.Join(", ", Enum.GetNames<SubjectRoleType>().Select(name => name.ToLowerInvariant()));

    /// <summary>The failure of a subject type that is not one of the set.</summary>
    public static AppError UnknownType()
    {
        return SubjectErrorTexts.TypeUnknown.ToError(AppErrorType.Validation);
    }

    /// <summary>The failure of a role that is not one of the set.</summary>
    public static AppError UnknownRole()
    {
        return SubjectErrorTexts.RoleUnknown.ToError(AppErrorType.Validation, [("Roles", RoleNames)]);
    }

    /// <summary>Trims a search text; null when blank.</summary>
    /// <param name="query">The text as sent.</param>
    public static string? Text(string? query)
    {
        return string.IsNullOrWhiteSpace(query) ? null : query.Trim();
    }

    /// <summary>Whether a taxonomy key is well formed, such as <c>style-fashion/womens-fashion</c>.</summary>
    /// <param name="domain">The normalized key.</param>
    public static bool IsDomainKey(string domain)
    {
        return TaxonomyKey().IsMatch(domain);
    }

    /// <summary>Whether <paramref name="node"/> is <paramref name="key"/> or sits under it; null keeps all.</summary>
    /// <param name="node">A subject's primary domain.</param>
    /// <param name="key">The normalized filter.</param>
    public static bool IsAtOrUnder(string? node, string? key)
    {
        return key is null || node is not null && (node == key || node.Length > key.Length && node.StartsWith(key, StringComparison.Ordinal) && node[key.Length] == '/');
    }

    /// <summary>Whether any day of an occurrence falls in a year.</summary>
    /// <param name="occurrence">The occurrence; without a stated last day it ends in the year it starts.</param>
    /// <param name="year">The year.</param>
    public static bool IsInYear(OccurrenceModel occurrence, int year)
    {
        return occurrence.Starts.Year <= year && year <= (occurrence.Ends ?? occurrence.Starts).Year;
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex TaxonomyKey();
}
