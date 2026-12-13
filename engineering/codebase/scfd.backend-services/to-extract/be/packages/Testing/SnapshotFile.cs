namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Reads a snapshot file from the test output directory and parses its lines into entries.</summary>
public static class SnapshotFile
{
    /// <summary>Reads a snapshot file's lines, as written.</summary>
    /// <param name="relativePath">The file's path relative to the test output directory.</param>
    /// <returns>The file's lines.</returns>
    /// <exception cref="FileNotFoundException">The file is missing from the test output directory.</exception>
    public static IReadOnlyList<string> ReadLines(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        var path = Path.Combine(AppContext.BaseDirectory, relativePath);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"The snapshot file '{relativePath}' is missing from the test output directory '{AppContext.BaseDirectory}'. Add it and "
                + "copy it to the output in the test project: <None Update=\"**/Snapshots/*.txt\" CopyToOutputDirectory=\"PreserveNewest\" />.",
                path);
        }

        return File.ReadAllLines(path);
    }

    /// <summary>Parses a snapshot's lines into its entries.</summary>
    /// <param name="lines">The snapshot's lines, as written.</param>
    /// <returns>The entries, trimmed and in file order; blank and <c>#</c> lines skipped, duplicates kept.</returns>
    public static IReadOnlyList<string> Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        return lines.Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith('#')).ToArray();
    }
}
