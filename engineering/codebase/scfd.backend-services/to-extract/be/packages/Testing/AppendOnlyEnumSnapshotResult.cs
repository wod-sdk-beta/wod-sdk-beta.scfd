using System.Text;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Holds how an enum's member names differ from the snapshot that lists them.</summary>
/// <remarks>A rename shows as one removed and one unlisted name.</remarks>
public sealed class AppendOnlyEnumSnapshotResult
{
    /// <summary>Initializes the differences between an enum's member names and its snapshot.</summary>
    /// <param name="enumName">The enum's name, for the failure message.</param>
    /// <param name="removed">The listed names that are no longer members, in listed order.</param>
    /// <param name="unlisted">The members the snapshot does not list, in declaration order.</param>
    /// <param name="duplicates">The names listed more than once, in listed order.</param>
    /// <param name="changed">The listed members whose value differs, each as its listed and current value.</param>
    public AppendOnlyEnumSnapshotResult(
        string enumName,
        IReadOnlyList<string> removed,
        IReadOnlyList<string> unlisted,
        IReadOnlyList<string> duplicates,
        IReadOnlyList<string>? changed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(enumName);
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(unlisted);
        ArgumentNullException.ThrowIfNull(duplicates);

        EnumName = enumName;
        Removed = removed;
        Unlisted = unlisted;
        Duplicates = duplicates;
        Changed = changed ?? [];
    }

    /// <summary>Gets the enum's name.</summary>
    public string EnumName { get; }

    /// <summary>Gets the listed names that are no longer members, in listed order.</summary>
    public IReadOnlyList<string> Removed { get; }

    /// <summary>Gets the members the snapshot does not list, in declaration order.</summary>
    public IReadOnlyList<string> Unlisted { get; }

    /// <summary>Gets the names listed more than once, in listed order.</summary>
    public IReadOnlyList<string> Duplicates { get; }

    /// <summary>Gets the listed members whose value differs, each as its listed and current value, in listed order.</summary>
    public IReadOnlyList<string> Changed { get; }

    /// <summary>Gets whether the snapshot lists every member once, at its value, and nothing else.</summary>
    public bool IsMatch => Removed.Count == 0 && Unlisted.Count == 0 && Duplicates.Count == 0 && Changed.Count == 0;

    /// <summary>Builds the failure message: the removed names, the lines to append and the duplicates.</summary>
    /// <param name="hint">An optional line printed after the removed names, such as how to retire a member instead.</param>
    /// <returns>The message, one name per line; empty when <see cref="IsMatch"/>.</returns>
    public string FailureMessage(string? hint = null)
    {
        if (IsMatch)
            return string.Empty;

        StringBuilder message = new();
        message.AppendLine($"The {EnumName} members snapshot does not match the enum.");

        if (Removed.Count > 0)
        {
            message.AppendLine($"Listed but no longer members of {EnumName} ({Removed.Count}); members are permanent: restore each:");

            foreach (var name in Removed)
                message.AppendLine(name);

            if (!string.IsNullOrWhiteSpace(hint))
                message.AppendLine(hint);
        }

        if (Unlisted.Count > 0)
        {
            message.AppendLine($"Members of {EnumName} not listed ({Unlisted.Count}); append these lines:");

            foreach (var name in Unlisted)
                message.AppendLine(name);
        }

        if (Changed.Count > 0)
        {
            message.AppendLine($"Listed at another value ({Changed.Count}); a member keeps its value for good: restore each:");

            foreach (var change in Changed)
                message.AppendLine(change);
        }

        if (Duplicates.Count > 0)
            message.AppendLine($"Listed more than once ({Duplicates.Count}): {string.Join(", ", Duplicates)}");

        return message.ToString().TrimEnd();
    }
}
