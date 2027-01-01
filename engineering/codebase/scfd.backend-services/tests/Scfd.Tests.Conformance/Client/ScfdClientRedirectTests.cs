using System.Net;
using System.Net.Sockets;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Client.Sources;
using WoD.Sdk.Beta.Be.Scfd.Client.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Conformance.Client;

/// <summary>A client that carries the API key follows no redirect, over real loopback listeners.</summary>
public sealed class ScfdClientRedirectTests
{
    private const string Key = "hv_UnitTestKey000000000000000000000";

    [Fact]
    public async Task Client_ShouldNotFollowARedirect_WhenItSendsAnApiKey()
    {
        using var service = new TcpListener(IPAddress.Loopback, 0);
        using var elsewhere = new TcpListener(IPAddress.Loopback, 0);
        service.Start();
        elsewhere.Start();
        var redirect = AnswerAsync(service, $"HTTP/1.1 307 Temporary Redirect\r\nLocation: http://localhost:{Port(elsewhere)}/elsewhere\r\n"
            + "Content-Length: 0\r\nConnection: close\r\n\r\n");
        var followed = AnswerAsync(elsewhere, "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 11\r\nConnection: close\r\n\r\n{\"data\":[]}");
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options =>
        {
            options.BaseAddress = new Uri($"http://127.0.0.1:{Port(service)}/");
            options.ApiKey = Key;
        });
        services.AddScfdRunClient();
        await using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IRunBroker>().HostsAsync();

        await redirect;
        followed.IsCompleted.Should().BeFalse("the redirect's host must never receive the key");
        result.IsSuccess.Should().BeFalse("a redirect is not the service's answer");
    }

    [Fact]
    public void Client_ShouldNotFollowARedirect_WhenTheConsumerSetsItsOwnHandler()
    {
        using var own = new SocketsHttpHandler { Proxy = new WebProxy("http://proxy.test:3128") };
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options =>
        {
            options.BaseAddress = new Uri("https://scfd.test/");
            options.ApiKey = Key;
        }).ConfigurePrimaryHttpMessageHandler(() => own);
        using var provider = services.BuildServiceProvider();

        _ = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("IRegistrationBroker");

        own.AllowAutoRedirect.Should().BeFalse("the consumer's proxy stays and the key still reaches one host");
        own.Proxy.Should().NotBeNull();
    }

    [Fact]
    public void EveryClientRegistration_ShouldTurnAutomaticRedirectsOff()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(Configure);
        services.AddScfdRealEstateClient(Configure);
        services.AddScfdDataClient();
        services.AddScfdRunClient();
        services.AddScfdSubjectClient();
        services.AddScfdContentSourceClient();
        var brokers = services.Where(service => service.ServiceType.IsInterface && service.ServiceType.Name.EndsWith("Broker", StringComparison.Ordinal))
            .Select(service => service.ServiceType.Name).Distinct().ToArray();
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpMessageHandlerFactory>();

        // The source directory broker shares the registration broker's client.
        foreach (var broker in brokers.Except(["IContentSourceDirectoryBroker"]))
        {
            var handler = factory.CreateHandler(broker);
            while (handler is DelegatingHandler delegating)
                handler = delegating.InnerHandler!;

            bool isFollowing = handler switch
            {
                SocketsHttpHandler sockets => sockets.AllowAutoRedirect,
                HttpClientHandler client => client.AllowAutoRedirect,
                _ => true,
            };
            isFollowing.Should().BeFalse($"{broker} sends the API key");
        }

        brokers.Should().HaveCount(10, "a new broker belongs in this list of registrations");

        static void Configure(ScfdClientOptions options)
        {
            options.BaseAddress = new Uri("https://scfd.test/");
            options.ApiKey = Key;
        }
    }

    private static int Port(TcpListener listener)
    {
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Answers the next connection with one canned response, once its request head arrived.</summary>
    private static async Task AnswerAsync(TcpListener listener, string response)
    {
        using var connection = await listener.AcceptTcpClientAsync();
        var stream = connection.GetStream();
        using var head = new StreamReader(stream, leaveOpen: true);
        while (!string.IsNullOrEmpty(await head.ReadLineAsync()))
        {
        }

        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(response));
    }
}
