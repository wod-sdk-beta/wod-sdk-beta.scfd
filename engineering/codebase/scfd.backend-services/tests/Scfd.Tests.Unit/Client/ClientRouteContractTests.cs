using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Client.Sources;
using WoD.Sdk.Beta.Be.Scfd.Client.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;

namespace Scfd.Tests.Unit.Client;

/// <summary>Every request of the HTTP client fits one controller action: verb, path, query names and body type.</summary>
public sealed class ClientRouteContractTests
{
    private static readonly IReadOnlyList<ServedAction> Served = ServedActions();

    [Fact]
    public async Task EveryClientCall_ShouldFitOneControllerAction()
    {
        var handler = new RecordingHandler();
        var services = new ServiceCollection();
        services.AddScfdClient(options =>
        {
            options.BaseAddress = new Uri("https://scfd.test/");
            options.ApiKey = "hv_UnitTestKey000000000000000000000";
        });
        services.AddScfdDataClient();
        services.AddScfdRunClient();
        services.AddScfdSubjectClient();
        services.AddScfdContentSourceClient();
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => handler));
        var brokers = services.Select(service => service.ServiceType)
            .Where(type => type.IsInterface && type.Name.EndsWith("Broker", StringComparison.Ordinal)).Distinct().ToList();
        await using var provider = services.BuildServiceProvider();

        brokers.Should().NotBeEmpty();
        using var scope = new AssertionScope();
        foreach (var broker in brokers)
        {
            foreach (var method in broker.GetMethods())
            {
                handler.Sent = null;
                await (Task)method.Invoke(provider.GetRequiredService(broker), [.. method.GetParameters().Select(parameter => Sample(parameter.ParameterType))])!;

                handler.Sent.Should().NotBeNull($"{broker.Name}.{method.Name} sends a request");
                if (handler.Sent is { } sent)
                    Served.Where(action => action.Serves(sent)).Should().ContainSingle($"{broker.Name}.{method.Name} sends {sent}");
            }
        }
    }

    /// <summary>Lists what every controller action binds, read from its attributes.</summary>
    private static IReadOnlyList<ServedAction> ServedActions()
    {
        return
        [
            .. from controller in new[] { typeof(ScfdServiceAccessOptions).Assembly, typeof(Program).Assembly }.SelectMany(assembly => assembly.GetTypes())
               where controller.IsSubclassOf(typeof(ControllerBase))
               let prefix = controller.GetCustomAttribute<RouteAttribute>()?.Template
               from action in controller.GetMethods()
               from verb in action.GetCustomAttributes<HttpMethodAttribute>()
               let path = verb.Template is not { } template ? prefix : template.StartsWith('/') ? template[1..] : $"{prefix}/{template}"
               select new ServedAction(verb.HttpMethods.Single(), TemplateParser.Parse(path),
                   [.. action.GetParameters().Where(parameter => parameter.IsDefined(typeof(FromQueryAttribute)))
                       .Select(
                           parameter => parameter.GetCustomAttribute<FromQueryAttribute>()!.Name ?? parameter.Name!)],
                   action.GetParameters().SingleOrDefault(parameter => parameter.IsDefined(typeof(FromBodyAttribute)))?.ParameterType),
        ];
    }

    /// <summary>Returns a value of the type that a client writes into its request.</summary>
    private static object? Sample(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type == typeof(string)) return "text";
        if (type == typeof(Guid)) return Guid.NewGuid();
        if (type == typeof(IReadOnlyCollection<Guid>)) return new[] { Guid.NewGuid() };
        if (type == typeof(bool)) return true;
        if (type == typeof(int)) return 1;
        if (type.IsEnum) return Enum.GetValues(type).GetValue(0);
        if (type.IsValueType) return Activator.CreateInstance(type);

        // A request record: the client reads its query values, and its body is never written here.
        var record = RuntimeHelpers.GetUninitializedObject(type);
        foreach (var property in type.GetProperties().Where(property => property.CanWrite
            && (property.PropertyType.IsValueType || property.PropertyType == typeof(string))))
            property.SetValue(record, Sample(property.PropertyType));
        return record;
    }

    /// <summary>Holds the parts of one request a controller binds.</summary>
    private sealed record SentRequest(
        string Method,
        string Path,
        IReadOnlyCollection<string> Query,
        Type? Body)
    {
        /// <inheritdoc />
        public override string ToString()
        {
            return $"{Method} {Path}?{string.Join('&', Query)} with {Body?.Name ?? "no body"}";
        }
    }

    /// <summary>Holds what one controller action binds.</summary>
    private sealed record ServedAction(
        string Method,
        RouteTemplate Path,
        IReadOnlyCollection<string> Query,
        Type? Body)
    {
        /// <summary>Whether the action answers the request and binds every part of it.</summary>
        public bool Serves(SentRequest sent)
        {
            var values = new RouteValueDictionary();

            return Method == sent.Method && Body == sent.Body && !sent.Query.Except(Query, StringComparer.Ordinal).Any()
                && new TemplateMatcher(Path, []).TryMatch(sent.Path, values)
                && Path.Parameters.Where(parameter => parameter.InlineConstraints.Any(constraint => constraint.Constraint == "guid"))
                    .All(parameter => Guid.TryParse((string?)values[parameter.Name!], out _));
        }
    }

    /// <summary>Remembers the last request and refuses it, so no answer is read.</summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public SentRequest? Sent { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            Sent = new SentRequest(request.Method.Method, url.AbsolutePath, [.. QueryHelpers.ParseQuery(url.Query).Keys], (request.Content as JsonContent)?.ObjectType);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
