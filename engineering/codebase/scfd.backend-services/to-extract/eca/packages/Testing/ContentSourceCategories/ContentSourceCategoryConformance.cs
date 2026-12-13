using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;

/// <summary>Provides the conformance suite every content source's category tests inherit.</summary>
/// <typeparam name="TExternal">The source's external enum, marked <c>[AppendOnly]</c>.</typeparam>
/// <typeparam name="TInternal">The source's internal enum.</typeparam>
/// <remarks>Described in <c>to-extract/eca/packages/Testing/README.md</c>.</remarks>
public abstract class ContentSourceCategoryConformance<TExternal, TInternal> : AppendOnlyEnumConformance<TExternal>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    /// <summary>Every external member declares a route.</summary>
    [Fact]
    public void ExternalRoutes_ShouldBeDeclaredOnEveryMember()
    {
        EnumCheck.Holds("ExternalRouteDeclared", ContentSourceCategoryChecks.ExternalRoutesDeclared<TExternal>());
    }

    /// <summary>The external enum declares a route pattern that is a regular expression.</summary>
    [Fact]
    public void ExternalRoutePattern_ShouldBeDeclared()
    {
        EnumCheck.Holds("ExternalRoutePatternDeclared", EnumRouteChecks.PatternDeclared<TExternal>());
    }

    /// <summary>The external enum's route pattern is ECA's route format.</summary>
    [Fact]
    public void ExternalRoutePattern_ShouldBeEcasFormat()
    {
        EnumCheck.Holds("ExternalRoutePatternEcas", ContentSourceCategoryChecks.ExternalRoutePatternIsEcas<TExternal>());
    }

    /// <summary>Every external route matches its enum's pattern.</summary>
    [Fact]
    public void ExternalRoutes_ShouldMatchThePattern()
    {
        EnumCheck.Holds("ExternalRouteCanonical", EnumRouteChecks.RoutesMatchPattern<TExternal>());
    }

    /// <summary>No two external members declare the same route.</summary>
    [Fact]
    public void ExternalRoutes_ShouldBeUnique()
    {
        EnumCheck.Holds("ExternalRouteUnique", EnumRouteChecks.RoutesUnique<TExternal>());
    }

    /// <summary>Every external member declares its English name.</summary>
    [Fact]
    public void ExternalDisplayNames_ShouldBeDeclared()
    {
        EnumCheck.Holds("ExternalDisplayNameDeclared", EnumDisplayNameChecks.Declared<TExternal>());
    }

    /// <summary>Every internal member declares its English name.</summary>
    [Fact]
    public void InternalDisplayNames_ShouldBeDeclared()
    {
        EnumCheck.Holds("InternalDisplayNameDeclared", EnumDisplayNameChecks.Declared<TInternal>());
    }

    /// <summary>Every internal parent is a defined member, never the member itself, on a chain that ends at a root.</summary>
    [Fact]
    public void InternalParents_ShouldBeValid()
    {
        EnumCheck.Holds("InternalParentValid", EnumTreeChecks.ParentsValid<TInternal>());
    }

    /// <summary>Every internal parent is a top category.</summary>
    [Fact]
    public void InternalTree_ShouldHaveTwoLevels()
    {
        EnumCheck.Holds("InternalDepthTwo", ContentSourceCategoryChecks.InternalDepthTwo<TInternal>());
    }

    /// <summary>Every mapped external is a defined member, named once, by one internal leaf.</summary>
    [Fact]
    public void Mappings_ShouldNameEachExternalOnce()
    {
        EnumCheck.Holds("MappingExternalOnce", EnumMapChecks.SourcesMappedOnce<TExternal, TInternal>());
    }

    /// <summary>Every internal leaf maps one external or more and no parent maps any.</summary>
    [Fact]
    public void Mappings_ShouldSitOnLeavesOnly()
    {
        EnumCheck.Holds("MappingLeafOnly", ContentSourceCategoryChecks.MappingOnLeavesOnly<TExternal, TInternal>());
    }

    /// <summary>No mapped external nests under another mapped one.</summary>
    [Fact]
    public void Mappings_ShouldNotNestOneMappedExternalUnderAnother()
    {
        EnumCheck.Holds("MappingExternalNotNested", ContentSourceCategoryChecks.MappedExternalsNotNested<TExternal, TInternal>());
    }

    /// <summary>Every external leaf is mapped, under a mapped external, or retired by a successor.</summary>
    [Fact]
    public void Mappings_ShouldCoverEveryExternalLeaf()
    {
        EnumCheck.Holds("MappingExternalLeafCovered", ContentSourceCategoryChecks.ExternalLeavesCovered<TExternal, TInternal>());
    }

    /// <summary>No external member carries <c>[Parent]</c> or <c>[MapsFrom]</c>.</summary>
    [Fact]
    public void ExternalMembers_ShouldCarryNoInternalAttributes()
    {
        EnumCheck.Holds("ExternalAttributePlaced", ContentSourceCategoryChecks.ExternalAttributesPlaced<TExternal>());
    }

    /// <summary>No internal member carries <c>[EnumRoute]</c>, <c>[Retired]</c> or <c>[RetiredBy]</c>.</summary>
    [Fact]
    public void InternalMembers_ShouldCarryNoExternalAttributes()
    {
        EnumCheck.Holds("InternalAttributePlaced", ContentSourceCategoryChecks.InternalAttributesPlaced<TInternal>());
    }

    /// <summary>No two members of either enum share a value.</summary>
    [Fact]
    public void Members_ShouldHaveValuesOfTheirOwn()
    {
        EnumCheck.Holds("MemberValueDistinct", [.. ContentSourceCategoryChecks.MemberValuesDistinct<TExternal>(), .. ContentSourceCategoryChecks.MemberValuesDistinct<TInternal>()]);
    }
}
