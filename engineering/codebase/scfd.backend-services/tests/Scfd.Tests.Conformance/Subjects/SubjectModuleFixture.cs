using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace Scfd.Tests.Conformance.Subjects;

/// <summary>Form 1: the module's registry, posts and subject reads over one fresh PostgreSQL database.</summary>
public sealed class SubjectModuleFixture : IAsyncLifetime
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 19, 9, 0, 0, TimeSpan.Zero));
    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    private TestDatabase database = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        ConnectionString = database = (await PostgresServer.SharedAsync()).NewDatabase("subject_conformance");
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(Clock);
        services.AddScfd().Configure(options => options.ConnectionString = ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdSubjectReads();
        Services = services.BuildServiceProvider(validateScopes: true);
        await Services.MigrateScfdOnStartupAsync("test");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        await database.DisposeAsync();
    }
}
