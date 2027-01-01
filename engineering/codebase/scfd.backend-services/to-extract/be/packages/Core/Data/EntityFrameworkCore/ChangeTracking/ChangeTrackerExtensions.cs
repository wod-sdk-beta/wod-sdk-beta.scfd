using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.ChangeTracking;

/// <summary>Extends change tracking with the checks of a write that bypasses it.</summary>
public static class ChangeTrackerExtensions
{
    private static readonly FieldError TrackedRow = new()
    {
        Property = nameof(IEntityWithId<Guid>.Id), Code = "TrackedRow", Message = "Supply a detached row.",
    };

    /// <summary>Requires that no tracked change waits to be saved.</summary>
    /// <param name="tracker">The change tracker of the write's context.</param>
    /// <exception cref="InvalidOperationException">A tracked change is pending.</exception>
    public static void RequireNoPendingChanges(this ChangeTracker tracker)
    {
        if (!tracker.AutoDetectChangesEnabled)
            tracker.DetectChanges();

        if (tracker.HasChanges())
            throw new InvalidOperationException("Save pending changes before upserting a range.");
    }

    /// <summary>Requires that no tracked entity has the key of a proposed row; the write would leave it stale.</summary>
    /// <typeparam name="TEntity">The range's entity.</typeparam>
    /// <typeparam name="TKey">The entity's unique key.</typeparam>
    /// <param name="tracker">The change tracker of the write's context.</param>
    /// <param name="rows">The proposed rows.</param>
    /// <exception cref="InvalidOperationException">A tracked entity has a key of the range.</exception>
    public static void RequireUntracked<TEntity, TKey>(this ChangeTracker tracker, IEnumerable<TEntity> rows)
        where TEntity : class, IHasKey<TKey>
        where TKey : notnull
    {
        var keys = rows.Select(row => row.Key).ToHashSet();
        if (tracker.Entries<TEntity>().Any(entry => keys.Contains(entry.Entity.Key)))
            throw new InvalidOperationException("Upsert a range from a scope that tracks none of its rows.");
    }

    /// <summary>Validates that the tracker does not track a proposed row already.</summary>
    /// <typeparam name="TEntity">The row's entity.</typeparam>
    /// <param name="tracker">The change tracker of the write's context.</param>
    /// <param name="row">The proposed row.</param>
    /// <returns>The error, or null when the row is detached.</returns>
    public static ValidationError? ValidateUntracked<TEntity>(this ChangeTracker tracker, TEntity row)
        where TEntity : class
    {
        return tracker.Context.Entry(row).State == EntityState.Detached ? null : ValidationError.From([TrackedRow]);
    }
}
