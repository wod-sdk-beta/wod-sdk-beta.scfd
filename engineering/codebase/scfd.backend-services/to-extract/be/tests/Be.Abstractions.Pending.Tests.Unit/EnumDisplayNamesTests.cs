using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the declared display name, the humanized fallback and <c>TryGetDeclared</c>.</summary>
public sealed class EnumDisplayNamesTests
{
    private enum SampleType
    {
        [EnumDisplayName("Mobile phones")]
        ElectronicsPhonesMobilePhones,

        [EnumDisplayName("SIM cards, tariffs and numbers")]
        SimCards,

        ElectronicsPhonesMobilePhones2,
        Other,
        PCGames,
        GamesForPC,
        Iphone15Pro,
        Snake_Case_Name,

        [EnumDisplayName("")]
        EmptyDeclared,

        [EnumDisplayName("   ")]
        BlankDeclared,
    }

    [Fact]
    public void Of_ShouldReturnTheDeclaredName_WhenTheMemberCarriesOne()
    {
        EnumDisplayNames<SampleType>.Of(SampleType.ElectronicsPhonesMobilePhones).Should().Be("Mobile phones");
        EnumDisplayNames<SampleType>.Of(SampleType.SimCards).Should().Be("SIM cards, tariffs and numbers");
    }

    [Fact]
    public void Of_ShouldHumanizeTheMemberName_WhenTheMemberCarriesNoAttribute()
    {
        EnumDisplayNames<SampleType>.Of(SampleType.ElectronicsPhonesMobilePhones2).Should().Be("Electronics phones mobile phones2");
        EnumDisplayNames<SampleType>.Of(SampleType.Other).Should().Be("Other");
        EnumDisplayNames<SampleType>.Of(SampleType.Iphone15Pro).Should().Be("Iphone15 pro");
        EnumDisplayNames<SampleType>.Of(SampleType.Snake_Case_Name).Should().Be("Snake case name");
    }

    [Fact]
    public void Of_ShouldKeepARunOfCapitalsAsWritten_WhenTheNameIsHumanized()
    {
        EnumDisplayNames<SampleType>.Of(SampleType.PCGames).Should().Be("PC games");
        EnumDisplayNames<SampleType>.Of(SampleType.GamesForPC).Should().Be("Games for PC");
    }

    [Fact]
    public void Of_ShouldHumanizeTheMemberName_WhenTheDeclaredNameIsBlank()
    {
        EnumDisplayNames<SampleType>.Of(SampleType.EmptyDeclared).Should().Be("Empty declared");
        EnumDisplayNames<SampleType>.Of(SampleType.BlankDeclared).Should().Be("Blank declared");
    }

    [Fact]
    public void Of_ShouldReturnTheNumber_WhenTheValueIsNotDefined()
    {
        EnumDisplayNames<SampleType>.Of((SampleType)99).Should().Be("99");
    }

    [Fact]
    public void TryGetDeclared_ShouldReturnTheDeclaredName_WhenTheMemberCarriesOne()
    {
        EnumDisplayNames<SampleType>.TryGetDeclared(SampleType.ElectronicsPhonesMobilePhones, out var name).Should().BeTrue();
        name.Should().Be("Mobile phones");
    }

    [Fact]
    public void TryGetDeclared_ShouldBeFalse_WhenTheMemberCarriesNoAttribute()
    {
        EnumDisplayNames<SampleType>.TryGetDeclared(SampleType.Other, out var name).Should().BeFalse();
        name.Should().BeNull();
    }

    [Fact]
    public void TryGetDeclared_ShouldBeFalse_WhenTheDeclaredNameIsBlank()
    {
        EnumDisplayNames<SampleType>.TryGetDeclared(SampleType.EmptyDeclared, out _).Should().BeFalse();
        EnumDisplayNames<SampleType>.TryGetDeclared(SampleType.BlankDeclared, out _).Should().BeFalse();
    }

    [Fact]
    public void TryGetDeclared_ShouldBeFalse_WhenTheValueIsNotDefined()
    {
        EnumDisplayNames<SampleType>.TryGetDeclared((SampleType)99, out _).Should().BeFalse();
    }
}
