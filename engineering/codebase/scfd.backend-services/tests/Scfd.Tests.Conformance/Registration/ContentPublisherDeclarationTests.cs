using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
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
    protected abstract Task<Result<ContentPublisherModel>> DeclareAsync(ContentPublisherSpec spec);

    /// <summary>A publisher's name is unique whatever its case, so another key declaring it is refused.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldRefuseANewKey_WhenTheNameRepeatsInAnyCase()
    {
        var unique = Unique();
        var publisher = Value(await DeclareAsync(new ContentPublisherSpec
        {
            Logo = ContentPublisherTestLogo.Svg,
            Key = new OrganizationKey($"afisha_{unique}"), Name = $"Afisha {unique}", Description = "Tashkent's listings",
        }));
        var refused = Error(await DeclareAsync(new ContentPublisherSpec
        {
            Logo = ContentPublisherTestLogo.Svg,
            Key = new OrganizationKey($"other_{unique}"), Name = $"AFISHA {unique}".ToUpperInvariant(),
            Description = "Another description.",
        }));

        publisher.Should().Match<ContentPublisherModel>(value => value.Name == $"Afisha {unique}"
            && value.Description == "Tashkent's listings" && value.IsRegistered && value.UpdatedAt == value.CreatedAt);
        refused.Type.Should().Be(AppErrorType.Conflict);
        refused.Message.Should().Contain($"'AFISHA {unique}'".ToUpperInvariant()).And.Contain($"'afisha_{unique}'").And.Contain($"'other_{unique}'");
        Value(await Broker.ListContentPublishersAsync()).Should().ContainSingle(item => item.Id == publisher.Id).Which.Should().BeEquivalentTo(publisher);
        Value(await Broker.ListContentPublishersAsync()).Should().NotContain(item => item.Key == $"other_{unique}");
    }

    /// <summary>A stated key identifies the publisher: declaring it again returns its holder under any name.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldReturnTheHolder_WhenTheKeyIsTaken()
    {
        var unique = Unique();
        var publisher = Value(await DeclareAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey($"keyed_{unique}"), Name = $"Keyed {unique}x", Description = "A test publisher." }));

        var byKey = Value(await DeclareAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey(publisher.Key), Name = $"Renamed {unique}", Description = "A test publisher." }));
        var other = Value(await DeclareAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey($"other_{unique}"), Name = $"Other {unique}", Description = "Another publisher." }));
        var byBoth = Value(await DeclareAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey(publisher.Key), Name = other.Name, Description = "A revised description." }));

        publisher.Key.Should().Be($"keyed_{unique}");
        byKey.Should().BeEquivalentTo(publisher);
        byBoth.Should().BeEquivalentTo(publisher);
        Value(await Broker.ListContentPublishersAsync()).Should().ContainSingle(item => item.Key == publisher.Key).Which.Id.Should().Be(publisher.Id);
    }

    /// <summary>A publisher's strings take a value as long as their column and read back as declared.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldKeepEveryStringAtItsColumnBound()
    {
        var name = Unique().PadRight(ContentPublisherConstants.MaxNameLength, 'n');
        var description = new string('d', ContentPublisherConstants.MaxDescriptionLength);
        var key = Unique().PadRight(OrganizationKey.MaxLength, 'k');

        var publisher = Value(await DeclareAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey(key), Name = name, Description = description }));

        (publisher.Key, publisher.Name, publisher.Description).Should().Be((key, name, description));
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];

    private static T Value<T>(Result<T> result) where T : notnull => result.ValueOrThrow();

    private static AppError Error<T>(Result<T> result) where T : notnull => result.Should().BeOfType<Result<T>.Failure>().Which.Error;
}

/// <summary>The declaration rules over the module's PostgreSQL store.</summary>
public sealed class ModuleContentPublisherDeclarationTests : ContentPublisherDeclarationRules, IClassFixture<ModuleFixture>, IDisposable
{
    private readonly AsyncServiceScope scope;

    public ModuleContentPublisherDeclarationTests(ModuleFixture fixture) => scope = fixture.Services.CreateAsyncScope();

    protected override IRegistrationBroker Broker => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

    protected override Task<Result<ContentPublisherModel>> DeclareAsync(ContentPublisherSpec spec) =>
        scope.ServiceProvider.GetRequiredService<IContentPublisherDeclarations>().DeclareContentPublisherAsync(spec);

    public void Dispose() => scope.Dispose();
}

/// <summary>The same rules over the test kit's fake, which the provisioners' unit tests declare through.</summary>
public sealed class FakeContentPublisherDeclarationTests : ContentPublisherDeclarationRules
{
    private readonly FakeRegistrationBroker registry = new(TimeProvider.System);

    protected override IRegistrationBroker Broker => registry;

    protected override Task<Result<ContentPublisherModel>> DeclareAsync(ContentPublisherSpec spec) => registry.DeclareContentPublisherAsync(spec);
}
