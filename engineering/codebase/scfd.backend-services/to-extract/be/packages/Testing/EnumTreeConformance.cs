using WoD.Sdk.Beta.Be.Foundation.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Provides the conformance suite a tree enum's tests inherit.</summary>
/// <typeparam name="TEnum">The tree enum, whose members carry <see cref="ParentAttribute"/>.</typeparam>
/// <remarks>Described in <c>to-extract/be/packages/Testing.ToExtract/README.md</c>.</remarks>
public abstract class EnumTreeConformance<TEnum>
    where TEnum : struct, Enum
{
    /// <summary>Every parent is a defined member, no member is its own parent, and no parent chain loops.</summary>
    [Fact]
    public void Parents_ShouldBeValid()
    {
        EnumCheck.Holds("ParentValid", EnumTreeChecks.ParentsValid<TEnum>());
    }
}
