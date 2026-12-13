using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the direct map a target enum declares from a source enum.</summary>
public sealed class EnumMapTests
{
    private enum CodeType
    {
        Flats,
        Rooms,
        Houses,
        Jobs,
        Gigs,
        Unused,
    }

    private enum SampleCategoryType
    {
        [MapsFrom(CodeType.Flats, CodeType.Rooms, CodeType.Flats)]
        Housing,

        [MapsFrom(CodeType.Houses)]
        Homes,

        [MapsFrom(CodeType.Jobs, CodeType.Gigs)]
        Work,

        // Gigs is listed by Work above too: Work, declared first, is its target.
        [MapsFrom(CodeType.Gigs)]
        Freelance,

        [MapsFrom]
        Empty,

        Plain,
    }

    private enum MarkedCategoryType
    {
        // Carries the attributes of the other readers beside its [MapsFrom]: they change nothing here.
        [EnumRoute("/housing/")]
        [Parent(Plain)]
        [Retired]
        [MapsFrom(CodeType.Flats)]
        Housing,

        [RetiredBy(Housing)]
        Old,

        Plain,
    }

    private enum EditionType
    {
        Old,

        [MapsFrom(Old)]
        New,
    }

    private enum SharedCategoryType
    {
        [MapsFrom(CodeType.Flats)]
        First,

        // Shares First's value, so First's sources stand and these are never read.
        [MapsFrom(CodeType.Jobs)]
        Alias = First,
    }

    private enum UndefinedSourceType
    {
        [MapsFrom(CodeType.Flats, (CodeType)99)]
        Target,
    }

    private enum ForeignSourceType
    {
        [MapsFrom(SampleCategoryType.Housing)]
        Target,
    }

    private enum TextSourceType
    {
        [MapsFrom("Flats")]
        Target,
    }

    [Fact]
    public void SourcesOf_ShouldListTheSourcesAsWritten()
    {
        EnumMap<CodeType, SampleCategoryType>.SourcesOf(SampleCategoryType.Housing).Should().Equal(CodeType.Flats, CodeType.Rooms, CodeType.Flats);
        EnumMap<CodeType, SampleCategoryType>.SourcesOf(SampleCategoryType.Work).Should().Equal(CodeType.Jobs, CodeType.Gigs);
    }

    [Fact]
    public void SourcesOf_ShouldBeEmpty_ForATargetWithNoSource()
    {
        EnumMap<CodeType, SampleCategoryType>.SourcesOf(SampleCategoryType.Plain).Should().BeEmpty();
        EnumMap<CodeType, SampleCategoryType>.SourcesOf(SampleCategoryType.Empty).Should().BeEmpty();
    }

    [Fact]
    public void TargetOf_ShouldBeTheTargetThatListsTheSource()
    {
        EnumMap<CodeType, SampleCategoryType>.TargetOf(CodeType.Flats).Should().Be(SampleCategoryType.Housing);
        EnumMap<CodeType, SampleCategoryType>.TargetOf(CodeType.Rooms).Should().Be(SampleCategoryType.Housing);
        EnumMap<CodeType, SampleCategoryType>.TargetOf(CodeType.Houses).Should().Be(SampleCategoryType.Homes);
        EnumMap<CodeType, SampleCategoryType>.TargetOf(CodeType.Jobs).Should().Be(SampleCategoryType.Work);
    }

    [Fact]
    public void TargetOf_ShouldBeTheFirstDeclaredTarget_WhenSeveralListTheSource()
    {
        EnumMap<CodeType, SampleCategoryType>.TargetOf(CodeType.Gigs).Should().Be(SampleCategoryType.Work);
    }

    [Fact]
    public void TargetOf_ShouldBeNull_ForASourceNoTargetLists()
    {
        EnumMap<CodeType, SampleCategoryType>.TargetOf(CodeType.Unused).Should().BeNull();
    }

    [Fact]
    public void Maps_ShouldKeyEveryTargetThatCarriesTheAttribute_AndEveryListedSource()
    {
        EnumMap<CodeType, SampleCategoryType>.Sources.Keys.Should().BeEquivalentTo([SampleCategoryType.Housing, SampleCategoryType.Homes, SampleCategoryType.Work, SampleCategoryType.Freelance, SampleCategoryType.Empty]);
        EnumMap<CodeType, SampleCategoryType>.Sources[SampleCategoryType.Empty].Should().BeEmpty();
        EnumMap<CodeType, SampleCategoryType>.Targets.Keys.Should().BeEquivalentTo([CodeType.Flats, CodeType.Rooms, CodeType.Houses, CodeType.Jobs, CodeType.Gigs]);
        EnumMap<CodeType, SampleCategoryType>.Targets[CodeType.Gigs].Should().Be(SampleCategoryType.Work);
    }

    [Fact]
    public void Map_ShouldIgnoreTheAttributesOfTheOtherReaders()
    {
        EnumMap<CodeType, MarkedCategoryType>.Sources.Keys.Should().BeEquivalentTo([MarkedCategoryType.Housing]);
        EnumMap<CodeType, MarkedCategoryType>.SourcesOf(MarkedCategoryType.Old).Should().BeEmpty();
        EnumMap<CodeType, MarkedCategoryType>.TargetOf(CodeType.Flats).Should().Be(MarkedCategoryType.Housing);
    }

    [Fact]
    public void MapWithinOneEnum_ShouldReadBothWays()
    {
        EnumMap<EditionType, EditionType>.SourcesOf(EditionType.New).Should().Equal(EditionType.Old);
        EnumMap<EditionType, EditionType>.TargetOf(EditionType.Old).Should().Be(EditionType.New);
        EnumMap<EditionType, EditionType>.TargetOf(EditionType.New).Should().BeNull();
    }

    [Fact]
    public void SharedTargetValue_ShouldKeepTheFirstDeclaredMembersSources()
    {
        EnumMap<CodeType, SharedCategoryType>.SourcesOf(SharedCategoryType.First).Should().Equal(CodeType.Flats);
        EnumMap<CodeType, SharedCategoryType>.TargetOf(CodeType.Jobs).Should().BeNull();
    }

    [Fact]
    public void Lookups_ShouldThrow_WhenTheValueIsNoMember()
    {
        FluentActions.Invoking(() => EnumMap<CodeType, SampleCategoryType>.SourcesOf((SampleCategoryType)99))
            .Should().Throw<ArgumentException>().WithMessage("*SampleCategoryType*99*").Which.ParamName.Should().Be("target");
        FluentActions.Invoking(() => EnumMap<CodeType, SampleCategoryType>.TargetOf((CodeType)99))
            .Should().Throw<ArgumentException>().WithMessage("*CodeType*99*").Which.ParamName.Should().Be("source");
    }

    [Fact]
    public void Read_ShouldThrow_WhenASourceIsNoDefinedMember_OnEveryUse()
    {
        FluentActions.Invoking(() => EnumMap<CodeType, UndefinedSourceType>.SourcesOf(UndefinedSourceType.Target))
            .Should().Throw<InvalidOperationException>().WithMessage("*UndefinedSourceType.Target*[MapsFrom]*99*CodeType*");
        FluentActions.Invoking(() => EnumMap<CodeType, UndefinedSourceType>.TargetOf(CodeType.Flats))
            .Should().Throw<InvalidOperationException>().WithMessage("*UndefinedSourceType.Target*[MapsFrom]*99*");
        FluentActions.Invoking(() => EnumMap<CodeType, ForeignSourceType>.Targets)
            .Should().Throw<InvalidOperationException>().WithMessage("*ForeignSourceType.Target*[MapsFrom]*SampleCategoryType value Housing*");
        FluentActions.Invoking(() => EnumMap<CodeType, TextSourceType>.Sources)
            .Should().Throw<InvalidOperationException>().WithMessage("*TextSourceType.Target*[MapsFrom]*'Flats'*");
    }
}
