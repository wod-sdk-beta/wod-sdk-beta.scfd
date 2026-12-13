namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Compares an enum's member names with a snapshot that lists them, one name per line.</summary>
/// <typeparam name="TEnum">The enum whose member names the snapshot lists.</typeparam>
public static class AppendOnlyEnumSnapshot<TEnum>
    where TEnum : struct, Enum
{
    /// <summary>Compares the enum's member names with a snapshot's lines.</summary>
    /// <param name="lines">The snapshot's lines, as written.</param>
    /// <returns>The removed, unlisted and duplicate names.</returns>
    public static AppendOnlyEnumSnapshotResult Compare(IEnumerable<string> lines)
    {
        var listed = SnapshotFile.Parse(lines);
        var members = Enum.GetNames<TEnum>();
        HashSet<string> memberSet = new(members, StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        HashSet<string> repeated = new(StringComparer.Ordinal);
        List<string> removed = [];
        List<string> duplicates = [];

        foreach (var name in listed)
        {
            if (!seen.Add(name))
            {
                if (repeated.Add(name))
                    duplicates.Add(name);
            }
            else if (!memberSet.Contains(name))
            {
                removed.Add(name);
            }
        }

        var unlisted = members.Where(member => !seen.Contains(member)).ToArray();

        return new AppendOnlyEnumSnapshotResult(typeof(TEnum).Name, removed, unlisted, duplicates);
    }

    /// <summary>Compares the enum's member names with a snapshot file in the test output directory.</summary>
    /// <param name="relativePath">The file's path relative to the test output directory.</param>
    /// <returns>The removed, unlisted and duplicate names.</returns>
    /// <exception cref="FileNotFoundException">The file is missing from the test output directory.</exception>
    public static AppendOnlyEnumSnapshotResult CompareFile(string relativePath)
    {
        return Compare(SnapshotFile.ReadLines(relativePath));
    }
}
