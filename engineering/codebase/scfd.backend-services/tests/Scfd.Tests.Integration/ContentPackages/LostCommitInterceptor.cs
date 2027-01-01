using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Makes a commit that reached the server end in an exception, as a lost acknowledgement does.</summary>
internal sealed class LostCommitInterceptor : DbTransactionInterceptor
{
    /// <summary>Gets or sets whether the next commit reports a connection failure after the server committed.</summary>
    internal bool IsArmed { get; set; }

    /// <inheritdoc />
    public override Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        return IsArmed
            ? throw new NpgsqlException("The commit's acknowledgement was lost.", new IOException("The connection closed."))
            : Task.CompletedTask;
    }
}
