using System.Collections.Frozen;
using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Platforms.ReadMethods;

/// <summary>Reads the ways each platform's content sources may be read.</summary>
/// <remarks>Described in <c>to-extract/platforms/platforms.md</c>.</remarks>
public static class PlatformReadMethods
{
    private static readonly Lazy<ReadMethodMaps> Maps = new(Read);

    /// <summary>Lists the read methods a platform declares.</summary>
    /// <param name="platform">The platform.</param>
    /// <returns>The declared read methods, its default first; empty when it declares none.</returns>
    /// <exception cref="ArgumentException"><paramref name="platform"/> is no member of the enum.</exception>
    public static IReadOnlyList<ContentSourceReadMethod> Of(PlatformInstanceType platform)
    {
        return Maps.Value.Lists.TryGetValue(platform, out var list) ? list : throw Lacks(platform);
    }

    /// <summary>Gets the read method a platform's content sources use unless told otherwise.</summary>
    /// <param name="platform">The platform.</param>
    /// <returns>The first read method the platform declares.</returns>
    /// <exception cref="ArgumentException"><paramref name="platform"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">The platform declares no read method.</exception>
    public static ContentSourceReadMethod DefaultOf(PlatformInstanceType platform)
    {
        var list = Of(platform);

        return list.Count > 0 ? list[0] : throw Undeclared(platform);
    }

    private static ReadMethodMaps Read()
    {
        Dictionary<PlatformInstanceType, IReadOnlyList<ContentSourceReadMethod>> lists = [];

        foreach (var field in typeof(PlatformInstanceType).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var platform = (PlatformInstanceType)Enum.ToObject(typeof(PlatformInstanceType), field.GetRawConstantValue()!);
            var declared = field.GetCustomAttribute<PlatformReadMethodsAttribute>()?.ReadMethods ?? [];

            lists.TryAdd(platform, declared.Distinct().ToArray());
        }

        return new ReadMethodMaps(lists.ToFrozenDictionary());
    }

    private static InvalidOperationException Undeclared(PlatformInstanceType platform)
    {
        return new InvalidOperationException($"{nameof(PlatformInstanceType)}.{platform} declares no read method: give it [PlatformReadMethods].");
    }

    private static ArgumentException Lacks(PlatformInstanceType platform)
    {
        return new ArgumentException($"{nameof(PlatformInstanceType)} has no member {platform}.", nameof(platform));
    }

    private sealed record ReadMethodMaps(FrozenDictionary<PlatformInstanceType, IReadOnlyList<ContentSourceReadMethod>> Lists);
}
