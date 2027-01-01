using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Conformance.Registration;

/// <summary>The in-host publisher declaration rules, shared by the module and the fake; no client form.</summary>
public abstract class ContentPublisherDeclarationRules
{
    /// <summary>Gets the registry the declared publishers are listed through.</summary>
    protected abstract IRegistrationBroker Broker { get; }

    /// <summary>Declares a publisher through the form under test.</summary>
    protected abstract Task<Result<ContentPublisherDto>> DeclareAsync(ContentPublisherSpec spec);

    /// <summary>A publisher's name is unique whatever its case, so another key declaring it is refused.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldRefuseANewKey_WhenTheNameRepeatsInAnyCase()
    {
        var unique = Unique();
        var publisher = (await DeclareAsync(new ContentPublisherSpec
        {
            Logo = ContentPublisherTestLogo.Svg,
            Key = new OrganizationKey($"afisha_{unique}"), Name = $"Afisha {unique}", Description = "Tashkent's listings",
        })).ValueOrThrow();
        var refused = Error(await DeclareAsync(new ContentPublisherSpec
        {
            Logo = ContentPublisherTestLogo.Svg,
            Key = new OrganizationKey($"other_{unique}"), Name = $"AFISHA {unique}".ToUpperInvariant(),
            Description = "Another description.",
        }));

        publisher.Should().Match<ContentPublisherDto>(value => value.Name == $"Afisha {unique}"
            && value.Description == "Tashkent's listings" && value.UpdatedAt == value.CreatedAt);
        refused.Type.Should().Be(AppErrorType.Conflict);
        refused.Message.Should().Contain($"'AFISHA {unique}'".ToUpperInvariant()).And.Contain($"'afisha_{unique}'").And.Contain($"'other_{unique}'");
        (await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Should().ContainSingle(item => item.Id == publisher.Id).Which.Should().BeEquivalentTo(publisher);
        (await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Should().NotContain(item => item.Key == $"other_{unique}");
    }

    /// <summary>A stated key identifies the publisher: declared again it takes the new words, but no other's name.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldUpdateTheHolder_WhenTheKeyIsTaken()
    {
        var unique = Unique();
        var spec = new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey($"keyed_{unique}"), Name = $"Keyed {unique}x", Description = "A test publisher." };
        var publisher = (await DeclareAsync(spec)).ValueOrThrow();
        var other = (await DeclareAsync(spec with { Key = new OrganizationKey($"other_{unique}"), Name = $"Other {unique}" })).ValueOrThrow();

        var renamed = (await DeclareAsync(spec with { Name = $"Renamed {unique}", Description = "A revised description." })).ValueOrThrow();
        var refused = Error(await DeclareAsync(spec with { Name = other.Name.ToUpperInvariant() }));

        renamed.Should().Match<ContentPublisherDto>(value => value.Id == publisher.Id && value.Name == $"Renamed {unique}"
            && value.Description == "A revised description.");
        refused.Type.Should().Be(AppErrorType.Conflict);
        (await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Should().ContainSingle(item => item.Key == publisher.Key).Which.Should().BeEquivalentTo(renamed);
    }

    /// <summary>A publisher's strings take a value as long as their column and read back as declared.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldKeepEveryStringAtItsColumnBound()
    {
        var name = Unique().PadRight(ContentPublisherConstants.MaxNameLength, 'n');
        var description = new string('d', ContentPublisherConstants.MaxDescriptionLength);
        var key = Unique().PadRight(OrganizationKey.MaxLength, 'k');

        var publisher = (await DeclareAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey(key), Name = name, Description = description })).ValueOrThrow();

        (publisher.Key, publisher.Name, publisher.Description).Should().Be((key, name, description));
    }

    private static string Unique()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        return result.Should().BeOfType<Result<T>.Failure>().Which.Error;
    }
}

/// <summary>The declaration rules over the module's PostgreSQL store, written through its range upsert.</summary>
public sealed class ModuleContentPublisherDeclarationTests : ContentPublisherDeclarationRules, IClassFixture<ModuleFixture>, IDisposable
{
    private readonly AsyncServiceScope _scope;

    public ModuleContentPublisherDeclarationTests(ModuleFixture fixture)
    {
        _scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Broker => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

    protected override Task<Result<ContentPublisherDto>> DeclareAsync(ContentPublisherSpec spec)
    {
        return ModuleSourceDeclarer.From(_scope.ServiceProvider).DeclareContentPublisherAsync(spec);
    }

    public void Dispose()
    {
        _scope.Dispose();
    }
}

/// <summary>The same rules over the test kit's fake, which the provisioners' unit tests declare through.</summary>
public sealed class FakeContentPublisherDeclarationTests : ContentPublisherDeclarationRules
{
    private readonly FakeRegistrationBroker _registry = new(SystemUtcClock.Instance);

    protected override IRegistrationBroker Broker => _registry;

    protected override Task<Result<ContentPublisherDto>> DeclareAsync(ContentPublisherSpec spec)
    {
        return _registry.DeclareContentPublisherAsync(spec);
    }
}
