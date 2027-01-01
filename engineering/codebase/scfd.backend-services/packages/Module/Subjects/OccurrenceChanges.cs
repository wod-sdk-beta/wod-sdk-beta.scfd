using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Tracks which occurrences a resolution or merge added, changed and removed, by id, for the save.</summary>
internal sealed class OccurrenceChanges
{
    /// <summary>Gets the ids of the occurrences the change created.</summary>
    internal HashSet<Guid> Added { get; } = [];

    /// <summary>Gets the ids of the occurrences the change edited.</summary>
    internal HashSet<Guid> Changed { get; } = [];

    /// <summary>Gets the ids of the occurrences the change removed.</summary>
    internal HashSet<Guid> Removed { get; } = [];

    /// <summary>Marks an occurrence as created; the save inserts it.</summary>
    internal void Add(OccurrenceEntity occurrence)
    {
        Added.Add(occurrence.Id);
    }

    /// <summary>Marks an occurrence as edited; the save updates it.</summary>
    internal void Change(OccurrenceEntity occurrence)
    {
        Changed.Add(occurrence.Id);
    }

    /// <summary>Marks an occurrence as removed; the save deletes it unless the change also created it.</summary>
    internal void Remove(OccurrenceEntity occurrence)
    {
        Removed.Add(occurrence.Id);
    }

    /// <summary>Whether the change removed the occurrence.</summary>
    internal bool IsRemoved(OccurrenceEntity occurrence)
    {
        return Removed.Contains(occurrence.Id);
    }

    /// <summary>Whether the save deletes the occurrence: removed, and stored before the change.</summary>
    internal bool IsDeleted(OccurrenceEntity occurrence)
    {
        return Removed.Contains(occurrence.Id) && !Added.Contains(occurrence.Id);
    }

    /// <summary>Whether the save writes the occurrence: kept, and created or edited by the change.</summary>
    internal bool IsWritten(OccurrenceEntity occurrence)
    {
        return !Removed.Contains(occurrence.Id) && (Added.Contains(occurrence.Id) || Changed.Contains(occurrence.Id));
    }

    /// <summary>Returns the occurrences the change did not remove.</summary>
    internal IEnumerable<OccurrenceEntity> Live(IEnumerable<OccurrenceEntity> occurrences)
    {
        return occurrences.Where(row => !IsRemoved(row));
    }
}
