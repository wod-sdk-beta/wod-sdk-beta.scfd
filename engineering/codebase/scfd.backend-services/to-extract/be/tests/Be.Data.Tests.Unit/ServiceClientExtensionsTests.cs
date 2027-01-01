using System.Net;
using System.Reflection;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Http.Auth.OAuth2;
using WoD.Sdk.Beta.Be.Http.Auth.OAuth2ClientCredentials;
using WoD.Sdk.Beta.Be.Http.Auth.OAuth2TokenExchange;

namespace Be.Data.Tests.Unit;

/// <summary>Checks the settings copy, the credential rules and the redirect switch of a service's own client.</summary>
public sealed class ServiceClientExtensionsTests
{
    private static readonly Uri Root = new("https://orders.test/api");

    [Fact]
    public void CopyTo_ShouldCopyEverySetting_ForEitherGrant()
    {
        var settings = Client() with
        {
            ClientPrivateKey = "synthetic-key", ClientPrivateKeyId = "kid", ClientAssertionAudience = "https://identity.test",
            Resource = "https://named.test", Scope = "orders.read", RefreshSkew = TimeSpan.FromSeconds(7),
        };
        settings.AdditionalParameters["audience"] = "orders";
        var service = new OAuth2ClientCredentialsOptions();
        var person = new OAuth2TokenExchangeOptions();

        settings.CopyTo(service, Root);
        settings.CopyTo(person, Root);

        // Read by reflection, so a setting core adds later fails here until the copy takes it.
        foreach (var setting in typeof(OAuth2TokenClientOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            setting.GetValue(settings).Should().NotBe(setting.GetValue(new OrdersIdentityOptions()), $"the test sets {setting.Name}");
            setting.GetValue(service).Should().BeEquivalentTo(setting.GetValue(settings), setting.Name);
            setting.GetValue(person).Should().BeEquivalentTo(setting.GetValue(settings), setting.Name);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void CopyTo_ShouldAskForTheServiceRootWithItsSlash_WhenNoResourceIsNamed(string? resource)
    {
        var target = new OAuth2ClientCredentialsOptions();

        (Client() with { Resource = resource }).CopyTo(target, Root);

        target.Resource.Should().Be("https://orders.test/api/");
    }

    [Theory]
    [InlineData("https://orders.test", "https://orders.test/")]
    [InlineData("https://orders.test/api", "https://orders.test/api/")]
    [InlineData("https://orders.test/api/", "https://orders.test/api/")]
    public void WithTrailingSlash_ShouldEndInOneSlash(string configured, string root)
    {
        new Uri(configured).WithTrailingSlash().AbsoluteUri.Should().Be(root);
    }

    [Fact]
    public void Validate_ShouldPass_WithAKeyWithIdentityOrWithNeither()
    {
        Failures(_ => { }).Should().BeEmpty();
        Failures(options => options.ApiKey = "key").Should().BeEmpty();
        Failures(options => options.Identity = Client()).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldNameTheOptionsAndTheBrokenRule()
    {
        Failures(options => options.BaseAddress = new Uri("/api", UriKind.Relative))
            .Should().Equal("OrdersClientOptions.BaseAddress must be an absolute URL.");
        Failures(options => (options.ApiKey, options.Identity) = ("key", Client()))
            .Should().Equal("OrdersClientOptions: set ApiKey or Identity, not both.");
        Failures(options => options.Identity = new OrdersIdentityOptions()).Should().Equal(
            "OrdersClientOptions.Identity.TokenEndpoint must be an absolute URL.",
            "OrdersClientOptions.Identity.ClientId is required.",
            "OrdersClientOptions.Identity: set ClientSecret or ClientPrivateKey, exactly one.");
        Failures(options => options.Identity = Client() with { ClientPrivateKey = "synthetic-key" })
            .Should().Equal("OrdersClientOptions.Identity: set ClientSecret or ClientPrivateKey, exactly one.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithoutRedirects_ShouldReturnTheRedirectAndKeepTheHandlersSettings(bool isSocketsHandler)
    {
        using var listener = new HttpListener();
        var address = Listen(listener);
        var answer = Task.Run(async () =>
        {
            var call = await listener.GetContextAsync();
            call.Response.Redirect("https://elsewhere.test/");
            call.Response.Close();
        });
        HttpMessageHandler handler = isSocketsHandler ? new SocketsHttpHandler { UseCookies = false } : new HttpClientHandler { UseCookies = false };
        var services = new ServiceCollection();
        services.AddHttpClient("orders").ConfigurePrimaryHttpMessageHandler(() => handler).WithoutRedirects();
        await using var provider = services.BuildServiceProvider();

        using var response = await provider.GetRequiredService<IHttpClientFactory>().CreateClient("orders")
            .GetAsync(address).WaitAsync(TimeSpan.FromSeconds(20));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (handler is SocketsHttpHandler { UseCookies: false } or HttpClientHandler { UseCookies: false }).Should().BeTrue();
        await answer.WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutRedirects_ShouldAlsoHoldForAHandler_WhenItIsSetLater(bool isSocketsHandler)
    {
        HttpMessageHandler own = isSocketsHandler ? new SocketsHttpHandler { UseCookies = false } : new HttpClientHandler { UseCookies = false };
        var services = new ServiceCollection();
        services.AddHttpClient("orders").WithoutRedirects().ConfigurePrimaryHttpMessageHandler(() => own);
        using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("orders");
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeSameAs(own);
        (handler is SocketsHttpHandler { AllowAutoRedirect: false, UseCookies: false } or HttpClientHandler { AllowAutoRedirect: false, UseCookies: false })
            .Should().BeTrue("a key header must not follow a redirect through the consumer's handler either");
    }

    private static Uri Listen(HttpListener listener)
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var address = new Uri($"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/");
        probe.Stop();
        listener.Prefixes.Add(address.AbsoluteUri);
        listener.Start();

        return address;
    }

    private static OrdersIdentityOptions Client()
    {
        return new()
        {
            TokenEndpoint = new Uri("https://identity.test/connect/token"), ClientId = "orders", ClientSecret = "synthetic-secret",
        };
    }

    private static IEnumerable<string> Failures(Action<OrdersClientOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddOptions<OrdersClientOptions>()
            .Configure(options => options.BaseAddress = Root)
            .Configure(configure)
            .ValidateServiceRoot(options => options.BaseAddress)
            .ValidateOneCredential(options => options.ApiKey, options => options.Identity)
            .ValidateOAuth2Client(options => options.Identity);
        using var provider = services.BuildServiceProvider();

        try
        {
            _ = provider.GetRequiredService<IOptions<OrdersClientOptions>>().Value;

            return [];
        }
        catch (OptionsValidationException refused)
        {
            return refused.Failures;
        }
    }

    private sealed record OrdersIdentityOptions : OAuth2TokenClientOptions;

    private sealed class OrdersClientOptions
    {
        public Uri? BaseAddress { get; set; }

        public string? ApiKey { get; set; }

        public OrdersIdentityOptions? Identity { get; set; }
    }
}
