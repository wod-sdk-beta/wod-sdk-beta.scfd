namespace Scfd.Tests.Migrations;

/// <summary>Compares lines with a file kept beside these tests, or writes the file when renewal is asked for.</summary>
internal static class ApprovedFile
{
    private const string WriteSwitch = "SCFD_WRITE_SCHEMA";

    private const string Renew = $"{WriteSwitch}=1 dotnet test tests/Scfd.Tests.Migrations --filter \"FullyQualifiedName~Migrations.Schema\"";

    /// <summary>Gets the folder of this test project's sources.</summary>
    public static string Folder { get; } = Locate();

    /// <summary>Fails when the lines differ from the file under <c>Snapshots/</c>.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="lines">The lines read now; a member of an object is indented under it.</param>
    public static void Verify(string name, IReadOnlyList<SchemaLine> lines)
    {
        var path = Path.Combine(Folder, "Snapshots", name);
        string text = string.Concat(lines.Select(line => line.Line + '\n'));

        if (Environment.GetEnvironmentVariable(WriteSwitch) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            return;
        }

        string approved = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";

        if (approved == text)
            return;

        var differences = SchemaDump.Differences(Parse(approved), lines).Take(40).ToList();
        Assert.Fail($"""
            Snapshots/{name} differs from what the migrations give now (- the file, + now):
            {(differences.Count == 0 ? "only the order or a repeated line differs" : string.Join('\n', differences))}
            When the change is meant, renew the file from scfd.backend-services and review its diff:
            {Renew}
            """);
    }

    /// <summary>Reads a file's lines back with the object each indented line belongs to.</summary>
    private static List<SchemaLine> Parse(string text)
    {
        var parent = "";
        var lines = new List<SchemaLine>();

        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!line.StartsWith(' '))
                parent = line.Split([" partitioned by ", " with (", " as ", ":"], StringSplitOptions.None)[0];

            lines.Add(new SchemaLine(parent, line));
        }

        return lines;
    }

    private static string Locate()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Scfd.BackendServices.slnx")))
                return Path.Combine(directory.FullName, "tests", "Scfd.Tests.Migrations");

        throw new InvalidOperationException("Scfd.BackendServices.slnx was not found above the test assembly.");
    }
}
