using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Each host shape registers every validator its services ask for; a missing one is silent.</summary>
public sealed class ValidatorRegistrationTests
{
    [Theory]
    [InlineData("the module alone")]
    [InlineData("the module and the sources")]
    [InlineData("the service")]
    [InlineData("the public service")]
    [InlineData("the search service")]
    public void Composition_ShouldRegisterEveryValidatorItsServicesAskFor(string shape)
    {
        var services = Compose(shape);
        var registered = services.Where(service => Argument(service.ServiceType, typeof(FluentValidation.IValidator<>)) is not null)
            .Select(service => Argument(service.ServiceType, typeof(FluentValidation.IValidator<>))).ToHashSet();
        var types = services.Select(Origin).Distinct()
            .Where(assembly => assembly?.GetName().Name is { } name && name.Contains("Scfd", StringComparison.Ordinal) && !name.Contains("Tests", StringComparison.Ordinal))
            .SelectMany(assembly => assembly!.GetTypes()).Where(type => !type.IsAbstract).ToList();

        var written = types.SelectMany(type => type.GetInterfaces()).Select(contract => Argument(contract, typeof(FluentValidation.IValidator<>)));
        var asked = types.SelectMany(type => type.GetConstructors()).SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => Argument(parameter.ParameterType, typeof(IValidator<>)));
        var needed = written.Concat(asked).Where(type => type is { IsGenericParameter: false }).Distinct().ToList();

        needed.Should().HaveCountGreaterThan(30);
        string.Join(", ", needed.Except(registered).Select(type => type!.Name)).Should().BeEmpty("a request without its validator is taken unchecked");
    }

    [Fact]
    public void Configure_ShouldRegisterEveryValidatorOnce_AsASingletonWithNoScopedService()
    {
        var builder = Builder("internal");
        builder.Configure();
        builder.Services.AddScoped<IDeliveryPostFilter, ScopedPostRule>();

        var validators = builder.Services.Where(row => !row.IsKeyedService && row.ServiceType.IsConstructedGenericType
            && row.ServiceType.GetGenericTypeDefinition() == typeof(FluentValidation.IValidator<>)).ToArray();

        validators.Select(row => row.ImplementationType!.Assembly.GetName().Name).Distinct().Should().HaveCountGreaterThan(3,
            "the module, the input rules, the aggregates and the host's own assemblies each register some");
        validators.GroupBy(row => (row.ServiceType, row.ImplementationType)).Should().OnlyContain(rows => rows.Count() == 1);
        validators.Where(row => row.Lifetime != ServiceLifetime.Singleton).Select(row => row.ImplementationType!.Name)
            .Should().BeEmpty("a request builds no validator");

        using var services = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        foreach (var type in validators.Select(row => row.ServiceType).Distinct())
            FluentActions.Invoking(() => services.GetServices(type).ToArray()).Should()
                .NotThrow("{0} may hold no scoped service", type.GenericTypeArguments[0].Name);

        using var request = services.CreateScope();
        var rules = request.ServiceProvider.GetRequiredService<IValidator<SubscriptionDeclaration>>();
        rules.Check(new SubscriptionDeclaration { TenantId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), FilterKey = ScopedPostRule.FilterKey })
            .Should().BeNull("a filter the host registers per scope is still a known one");
    }

    private static IServiceCollection Compose(string shape)
    {
        var builder = Builder(shape == "the public service" ? "public" : "internal");

        switch (shape)
        {
            case "the module alone":
                return new ServiceCollection().AddScfd().Services;
            case "the module and the sources":
                return new ServiceCollection().AddScfd().Services.AddOcharoEventContentSources().AddScfdListingContentSources();
            case "the search service":
                return builder.ConfigureRealEstateSearch(typeof(Program).Assembly).Services;
            default:
                builder.Configure();

                return builder.Services;
        }
    }

    private static WebApplicationBuilder Builder(string audience)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name, EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic", ["Scfd:Sources:Audience"] = audience,
        });

        return builder;
    }

    /// <summary>Returns the assembly that brought a service: of its type, its instance or its factory.</summary>
    private static Assembly? Origin(ServiceDescriptor service)
    {
        return service.IsKeyedService
            ? (service.KeyedImplementationType ?? service.KeyedImplementationInstance?.GetType() ?? service.KeyedImplementationFactory?.Method.DeclaringType)?.Assembly
            : (service.ImplementationType ?? service.ImplementationInstance?.GetType() ?? service.ImplementationFactory?.Method.DeclaringType)?.Assembly;
    }

    private static Type? Argument(Type type, Type contract)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == contract ? type.GetGenericArguments()[0] : null;
    }

    private sealed class ScopedPostRule : IDeliveryPostFilter
    {
        internal const string FilterKey = "scoped-filter-v1";

        public string Key => FilterKey;

        public bool IsMatch(PostEnvelope envelope)
        {
            return true;
        }
    }
}
