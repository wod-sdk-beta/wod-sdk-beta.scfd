using WoD.Sdk.Beta.Be.Foundation.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Provides the conformance suite a mapped enum pair's tests inherit.</summary>
/// <typeparam name="TSource">The enum mapped from.</typeparam>
/// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
/// <remarks>Described in <c>to-extract/be/packages/Testing.ToExtract/README.md</c>.</remarks>
public abstract class EnumMapConformance<TSource, TTarget>
    where TSource : struct, Enum
    where TTarget : struct, Enum
{
    /// <summary>Every source is a defined member listed once, on one target.</summary>
    [Fact]
    public void Map_ShouldListEachSourceOnce()
    {
        EnumCheck.Holds("SourceMappedOnce", EnumMapChecks.SourcesMappedOnce<TSource, TTarget>());
    }
}
