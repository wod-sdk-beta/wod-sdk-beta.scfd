using WoD.Sdk.Beta.Be.Foundation.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Provides the conformance suite a routed enum's tests inherit.</summary>
/// <typeparam name="TEnum">The routed enum, whose members carry <see cref="EnumRouteAttribute"/>.</typeparam>
/// <remarks>Described in <c>to-extract/be/packages/Testing.ToExtract/README.md</c>.</remarks>
public abstract class EnumRouteConformance<TEnum>
    where TEnum : struct, Enum
{
    /// <summary>The enum declares an <see cref="EnumRoutePatternAttribute"/> that is a regular expression.</summary>
    [Fact]
    public void RoutePattern_ShouldBeDeclared()
    {
        EnumCheck.Holds("RoutePatternDeclared", EnumRouteChecks.PatternDeclared<TEnum>());
    }

    /// <summary>Every route matches the enum's pattern.</summary>
    [Fact]
    public void Routes_ShouldMatchThePattern()
    {
        EnumCheck.Holds("RouteMatchesPattern", EnumRouteChecks.RoutesMatchPattern<TEnum>());
    }

    /// <summary>No two members declare the same route.</summary>
    [Fact]
    public void Routes_ShouldBeUnique()
    {
        EnumCheck.Holds("RouteUnique", EnumRouteChecks.RoutesUnique<TEnum>());
    }
}
