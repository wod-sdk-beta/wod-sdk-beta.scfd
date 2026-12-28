using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

public sealed class InMemoryFetchHostRepositoryConformanceTests : FetchHostRepositoryConformance
{
    protected override IFetchHostRepository Repository { get; } = new InMemoryFetchHostRepository();
}

public sealed class InMemoryFetchHostRepositoryTests
{
    [Fact]
    public async Task AcquireAsync_ShouldSerializeOneHost_AndLeaveOtherHostsFree()
    {
        var repository = new InMemoryFetchHostRepository();
        var first = await repository.AcquireAsync("example.com", CancellationToken.None);

        var same = repository.AcquireAsync("example.com", CancellationToken.None);
        await using (await repository.AcquireAsync("other.example", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5)))
            same.IsCompleted.Should().BeFalse("a host's lease is held until it is disposed");

        first.State.NextAllowedAt = DateTimeOffset.UnixEpoch.AddHours(1);
        await first.DisposeAsync();
        await first.DisposeAsync();

        await using var next = await same.WaitAsync(TimeSpan.FromSeconds(5));
        next.State.NextAllowedAt.Should().Be(DateTimeOffset.UnixEpoch.AddHours(1), "a host keeps its state for the process");
        repository.AcquireAsync("example.com", CancellationToken.None).IsCompleted.Should().BeFalse("a second disposal releases nothing");
    }

    [Fact]
    public async Task SaveValidatorsAsync_ShouldKeepTheNewestUrls_AndDropTheOldest()
    {
        var repository = new InMemoryFetchHostRepository();
        await using var lease = await repository.AcquireAsync("example.com", CancellationToken.None);

        for (int index = 0; index <= InMemoryFetchHostRepository.MaximumValidators; index++)
            await lease.SaveValidatorsAsync($"https://example.com/{index}", new ResponseValidators($"\"{index}\"", null), CancellationToken.None);
        await lease.SaveValidatorsAsync("https://example.com/1", new ResponseValidators("\"again\"", null), CancellationToken.None);

        (await lease.GetValidatorsAsync("https://example.com/0", CancellationToken.None)).Should().BeNull();
        (await lease.GetValidatorsAsync("https://example.com/1", CancellationToken.None))!.ETag.Should().Be("\"again\"");
        (await lease.GetValidatorsAsync($"https://example.com/{InMemoryFetchHostRepository.MaximumValidators}", CancellationToken.None))
            .Should().NotBeNull();
    }

    [Fact]
    public void AddSourceCollection_ShouldDefaultToTheInMemoryStore_AndBindTheSectionOverTheCode()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Sources:Fetch:UserAgent"] = "Haven/1.0 (+https://example.org/bot)" })
            .Build();
        var services = new ServiceCollection();
        services.AddSourceCollection(configuration, fetch => fetch.UserAgent = "Code/1.0");
        services.AddSourceCollection();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IFetchHostRepository>().Should().BeOfType<InMemoryFetchHostRepository>();
        provider.GetRequiredService<IOptions<SourceFetchOptions>>().Value.UserAgent.Should().Be("Haven/1.0 (+https://example.org/bot)");
        services.Count(service => service.ServiceType == typeof(IPageFetcher)).Should().Be(1, "a second call adds no registration");
    }
}
