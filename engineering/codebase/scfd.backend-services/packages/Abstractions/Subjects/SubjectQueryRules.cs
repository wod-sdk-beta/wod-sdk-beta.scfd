using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Holds the request rules every <see cref="ISubjectsBroker"/> form applies, so all refuse alike.</summary>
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
    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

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

    /// <summary>The failure of a subject type that is not one of the set.</summary>
    public static AppError UnknownType() => SubjectErrors.Invalid("The type is event or listing.");

    /// <summary>The failure of a role that is not one of the set.</summary>
    public static AppError UnknownRole() => SubjectErrors.Invalid(
        $"The role is one of {string.Join(", ", Enum.GetNames<SubjectRoleType>().Select(name => name.ToLowerInvariant()))}.");

    /// <summary>Trims a search text; null when blank.</summary>
    /// <param name="query">The text as sent.</param>
    public static string? Text(string? query) => string.IsNullOrWhiteSpace(query) ? null : query.Trim();

    /// <summary>Whether a taxonomy key is well formed, such as <c>style-fashion/womens-fashion</c>.</summary>
    /// <param name="domain">The normalized key.</param>
    public static bool IsDomainKey(string domain) => TaxonomyKey().IsMatch(domain);

    /// <summary>Whether <paramref name="node"/> is <paramref name="key"/> or sits under it; null keeps all.</summary>
    /// <param name="node">A subject's primary domain.</param>
    /// <param name="key">The normalized filter.</param>
    public static bool IsAtOrUnder(string? node, string? key) =>
        key is null || node is not null && (node == key || node.Length > key.Length && node.StartsWith(key, StringComparison.Ordinal) && node[key.Length] == '/');

    /// <summary>Whether any day of an occurrence falls in a year.</summary>
    /// <param name="occurrence">The occurrence; without a stated last day it ends in the year it starts.</param>
    /// <param name="year">The year.</param>
    public static bool IsInYear(OccurrenceModel occurrence, int year) =>
        occurrence.Starts.Year <= year && year <= (occurrence.Ends ?? occurrence.Starts).Year;

    /// <summary>Checks a search; null when it is valid.</summary>
    /// <param name="query">The trimmed text, or null.</param>
    /// <param name="year">The year, or null.</param>
    /// <param name="subjectType">The normalized type, or null.</param>
    /// <param name="domain">The normalized domain, or null.</param>
    /// <param name="limit">The most subjects.</param>
    public static AppError? Search(string? query, int? year, SubjectType? subjectType, string? domain, int limit) =>
        query is { Length: > MaxQueryLength } ? SubjectErrors.Invalid($"The query must be 1 to {MaxQueryLength} characters.")
        : limit is < 1 or > SubjectRouteConstants.MaxSearchLimit ? SubjectErrors.Invalid($"The limit must be between 1 and {SubjectRouteConstants.MaxSearchLimit}.")
        : Year(year) ?? Filters(subjectType, domain);

    /// <summary>Checks a subject's posts request; null when it is valid.</summary>
    /// <param name="year">The year, or null.</param>
    /// <param name="role">The normalized role, or null.</param>
    /// <param name="limit">The page size.</param>
    public static AppError? Posts(int? year, SubjectRoleType? role, int limit) =>
        Year(year) is { } invalid ? invalid
        : role is { } wanted && !Enum.IsDefined(wanted) ? UnknownRole()
        : limit is < 1 or > SubjectRouteConstants.MaxPostsLimit ? SubjectErrors.Invalid($"The limit must be between 1 and {SubjectRouteConstants.MaxPostsLimit}.")
        : null;

    /// <summary>Checks a calendar window; null when it is valid.</summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="subjectType">The normalized type, or null.</param>
    /// <param name="domain">The normalized domain, or null.</param>
    public static AppError? Calendar(DateOnly from, DateOnly to, SubjectType? subjectType, string? domain) =>
        to < from ? SubjectErrors.Invalid("The window's last day must not come before its first.")
        : to.DayNumber - from.DayNumber > SubjectRouteConstants.MaxCalendarDays
            ? SubjectErrors.Invalid($"The window spans at most {SubjectRouteConstants.MaxCalendarDays} days after its first day.")
        : Filters(subjectType, domain);

    /// <summary>Checks a change feed request; null when it is valid.</summary>
    /// <param name="limit">The page size.</param>
    /// <param name="subjectType">The normalized type, or null.</param>
    /// <param name="domain">The normalized domain, or null.</param>
    public static AppError? Events(int limit, SubjectType? subjectType, string? domain) =>
        limit is < 1 or > SubjectRouteConstants.MaxEventsLimit ? SubjectErrors.Invalid($"The limit must be between 1 and {SubjectRouteConstants.MaxEventsLimit}.")
        : Filters(subjectType, domain);

    private static AppError? Year(int? year) =>
        year is < MinYear or > MaxYear ? SubjectErrors.Invalid($"The year must be between {MinYear} and {MaxYear}.") : null;

    private static AppError? Filters(SubjectType? subjectType, string? domain) =>
        subjectType is { } type && !Enum.IsDefined(type) ? UnknownType()
        : domain is not null && !IsDomainKey(domain) ? SubjectErrors.Invalid("The domain is a taxonomy key such as style-fashion.")
        : null;

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex TaxonomyKey();
}
