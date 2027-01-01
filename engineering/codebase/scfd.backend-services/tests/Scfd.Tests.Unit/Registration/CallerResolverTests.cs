using System.Reflection;
using System.Security.Claims;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Unit.Registration;

/// <summary>Checks how often one request's resolver reads the caller's key, and when it takes the registry.</summary>
public sealed class CallerResolverTests
{
    [Fact]
    public async Task ResolveAsync_ShouldReadTheKeyOncePerRequest()
    {
        var broker = DispatchProxy.Create<IRegistrationBroker, KeyStore>();
        var store = (KeyStore)(object)broker;
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ApiKeyAuthenticationDefaults.KeyIdClaim, Guid.NewGuid().ToString())], ApiKeyAuthenticationDefaults.Scheme));
        using var services = new ServiceCollection().AddSingleton(broker).BuildServiceProvider();

        CallerResolver Request()
        {
            return new(services, Options.Create(new ScfdServiceAccessOptions()), Options.Create(new ScfdConsoleOptions()));
        }

        var request = Request();

        await request.ResolveAsync(user, CancellationToken.None);
        await request.ResolveAsync(user, CancellationToken.None);

        store.Reads.Should().Be(1, "the same request asks twice");

        await Request().ResolveAsync(user, CancellationToken.None);

        store.Reads.Should().Be(2, "nothing is kept beyond the request");
    }

    [Fact]
    public async Task ResolveAsync_ShouldNotTakeTheRegistry_ForTheOperatorKey()
    {
        using var services = new ServiceCollection()
            .AddScoped<IRegistrationBroker>(_ => throw new InvalidOperationException("The registry was built."))
            .BuildServiceProvider();
        using var request = services.CreateScope();
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ApiKeyAuthenticationDefaults.KeyIdClaim, ApiKeyConstants.OperatorKeyId)], ApiKeyAuthenticationDefaults.Scheme));
        var callers = new CallerResolver(request.ServiceProvider, Options.Create(new ScfdServiceAccessOptions()),
            Options.Create(new ScfdConsoleOptions()));

        var caller = await callers.ResolveAsync(user, CancellationToken.None);

        caller!.IsOperator.Should().BeTrue();
    }

    /// <summary>Stands in for the registry: counts key reads and finds no key.</summary>
    public class KeyStore : DispatchProxy
    {
        public int Reads { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            targetMethod!.Name.Should().Be(nameof(IRegistrationBroker.GetApiKeyAsync));
            Reads++;
            return Task.FromResult(Result<ApiKeyModel>.Fail(AppErrorFactory.NotFound("No such key.")));
        }
    }
}
