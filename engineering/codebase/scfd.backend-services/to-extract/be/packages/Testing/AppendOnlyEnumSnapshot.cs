using System.Globalization;
using System.Reflection;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Compares an enum's members with a snapshot that lists them, one <c>Name = value</c> per line.</summary>
/// <typeparam name="TEnum">The enum whose members the snapshot lists.</typeparam>
public static class AppendOnlyEnumSnapshot<TEnum>
    where TEnum : struct, Enum
{
    /// <summary>Compares the enum's members with a snapshot's lines.</summary>
    /// <param name="lines">The snapshot's lines, as written.</param>
    /// <returns>The removed, unlisted, duplicate and changed members.</returns>
    public static AppendOnlyEnumSnapshotResult Compare(IEnumerable<string> lines)
    {
        var listed = SnapshotFile.Parse(lines);
        var members = Members();
        var values = members.ToDictionary(member => member.Name, member => member.Value, StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        HashSet<string> repeated = new(StringComparer.Ordinal);
        List<string> removed = [];
        List<string> duplicates = [];
        List<string> changed = [];

        foreach (var entry in listed)
        {
            var at = entry.IndexOf('=', StringComparison.Ordinal);
            var name = (at < 0 ? entry : entry[..at]).Trim();
            var value = at < 0 ? null : entry[(at + 1)..].Trim();

            if (!seen.Add(name))
            {
                if (repeated.Add(name))
                    duplicates.Add(name);
            }
            else if (!values.TryGetValue(name, out var current))
            {
                removed.Add(name);
            }
            else if (!string.Equals(value, current, StringComparison.Ordinal))
            {
                changed.Add($"{name} = {value ?? "(no value)"}, now {current}");
            }
        }

        var unlisted = members.Where(member => !seen.Contains(member.Name)).Select(member => $"{member.Name} = {member.Value}").ToArray();

        return new AppendOnlyEnumSnapshotResult(typeof(TEnum).Name, removed, unlisted, duplicates, changed);
    }

    /// <summary>Compares the enum's members with a snapshot file in the test output directory.</summary>
    /// <param name="relativePath">The file's path relative to the test output directory.</param>
    /// <returns>The removed, unlisted, duplicate and changed members.</returns>
    /// <exception cref="FileNotFoundException">The file is missing from the test output directory.</exception>
    public static AppendOnlyEnumSnapshotResult CompareFile(string relativePath)
    {
        return Compare(SnapshotFile.ReadLines(relativePath));
    }

    private static (string Name, string Value)[] Members()
    {
        return [.. typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (field.Name, Convert.ToString(field.GetRawConstantValue(), CultureInfo.InvariantCulture) ?? string.Empty))];
    }
}
