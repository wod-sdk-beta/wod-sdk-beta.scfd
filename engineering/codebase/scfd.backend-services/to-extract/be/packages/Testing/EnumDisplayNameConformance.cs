using WoD.Sdk.Beta.Be.Foundation.Naming;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Provides the conformance suite the tests of an enum read by a person inherit.</summary>
/// <typeparam name="TEnum">The enum, whose members carry <see cref="EnumDisplayNameAttribute"/>.</typeparam>
/// <remarks>Described in <c>to-extract/be/packages/Testing.ToExtract/README.md</c>.</remarks>
public abstract class EnumDisplayNameConformance<TEnum>
    where TEnum : struct, Enum
{
    /// <summary>Every member carries a non-blank <see cref="EnumDisplayNameAttribute"/>.</summary>
    [Fact]
    public void DisplayNames_ShouldBeDeclared()
    {
        EnumCheck.Holds("DisplayNameDeclared", EnumDisplayNameChecks.Declared<TEnum>());
    }
}
