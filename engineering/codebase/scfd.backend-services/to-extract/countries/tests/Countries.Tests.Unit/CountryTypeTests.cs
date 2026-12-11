using System.Reflection;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Countries.Attributes;
using WoD.Sdk.Beta.Be.Countries.Enums;

namespace Countries.Tests.Unit;

/// <summary>Pins the ISO 3166-1 declarations: every member carries well-formed, unique codes.</summary>
public sealed class CountryTypeTests
{
    private const int AssignedCodeCount = 249;

    private static readonly IReadOnlyList<(CountryType Member, CountryCodesAttribute[] Codes)> Members =
        Enum.GetValues<CountryType>()
            .Select(member => (member, typeof(CountryType).GetField(member.ToString())!.GetCustomAttributes<CountryCodesAttribute>(false).ToArray()))
            .ToList();

    [Fact]
    public void Members_ShouldMatchTheNumberOfOfficiallyAssignedCodes()
    {
        Members.Should().HaveCount(AssignedCodeCount);
    }

    [Fact]
    public void Members_ShouldEachCarryExactlyOneCountryCodes()
    {
        Members.Where(entry => entry.Codes.Length != 1).Select(entry => entry.Member).Should().BeEmpty();
    }

    [Fact]
    public void Codes_ShouldBeWellFormed()
    {
        var codes = Members.Select(entry => (entry.Member, Code: entry.Codes.Single())).ToList();

        codes.Where(entry => !Regex.IsMatch(entry.Code.Alpha2, "^[A-Z]{2}$")).Select(entry => entry.Member).Should().BeEmpty();
        codes.Where(entry => !Regex.IsMatch(entry.Code.Alpha3, "^[A-Z]{3}$")).Select(entry => entry.Member).Should().BeEmpty();
        codes.Where(entry => !Regex.IsMatch(entry.Code.Numeric, "^[0-9]{3}$")).Select(entry => entry.Member).Should().BeEmpty();
    }

    [Fact]
    public void Codes_ShouldBeUniqueAcrossMembers()
    {
        var codes = Members.Select(entry => entry.Codes.Single()).ToList();

        codes.Select(code => code.Alpha2).Should().OnlyHaveUniqueItems();
        codes.Select(code => code.Alpha3).Should().OnlyHaveUniqueItems();
        codes.Select(code => code.Numeric).Should().OnlyHaveUniqueItems();
    }
}
