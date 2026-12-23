using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Checks how long a post write waits for the posts lock.</summary>
[Collection("Post delivery transactions")]
public sealed class PostsLockTests
{
    [Fact]
    public async Task LockPosts_ShouldOutwaitTheCommandTimeout_AndStillObeyCancellation()
    {
        await using var host = await PostHost.StartAsync();
        await using var holder = await OpenAsync(host, commandTimeout: 30);
        await using var held = await holder.BeginTransactionAsync();
        await holder.LockPostsAsync(held, CancellationToken.None);
        await using var patient = await OpenAsync(host, commandTimeout: 1);
        await using var later = await patient.BeginTransactionAsync();
        await using var cancelled = await OpenAsync(host, commandTimeout: 1);
        await using var never = await cancelled.BeginTransactionAsync();
        using var cancellation = new CancellationTokenSource();

        var waiting = patient.LockPostsAsync(later, CancellationToken.None);
        var stopping = cancelled.LockPostsAsync(never, cancellation.Token);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 2);
        // The wait has to outlast the one-second command timeout, so real time passes here.
        await Task.WhenAny(waiting, stopping, Task.Delay(TimeSpan.FromSeconds(2)));

        (waiting.IsCompleted, stopping.IsCompleted).Should().Be((false, false));
        await cancellation.CancelAsync();
        await stopping.Invoking(task => task).Should().ThrowAsync<OperationCanceledException>();
        await held.CommitAsync();
        await waiting;
    }

    private static async Task<NpgsqlConnection> OpenAsync(PostHost host, int commandTimeout)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(host.ConnectionString) { CommandTimeout = commandTimeout }.ConnectionString);
        await connection.OpenAsync();

        return connection;
    }
}
