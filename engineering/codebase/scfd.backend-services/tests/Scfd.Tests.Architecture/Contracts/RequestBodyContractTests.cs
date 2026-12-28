using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace Scfd.Tests.Architecture.Contracts;

/// <summary>A client sends the body a controller binds, so the shape is the contract's, not the host's.</summary>
public sealed class RequestBodyContractTests
{
    [Fact]
    public void RequestBodies_ShouldBeDeclaredOutsideTheHost()
    {
        var host = Assembly.Load("WoD.Sdk.Beta.Be.Scfd.Hosting");

        var bodies = host.GetExportedTypes()
            .Where(type => type.IsAssignableTo(typeof(ControllerBase)))
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .SelectMany(method => method.GetParameters())
            .Where(parameter => parameter.IsDefined(typeof(FromBodyAttribute)))
            .Select(parameter => parameter.ParameterType)
            .ToList();

        Assert.NotEmpty(bodies);
        Assert.Empty(bodies.Where(body => body.Assembly == host).Select(body => body.Name).Order(StringComparer.Ordinal));
    }
}
