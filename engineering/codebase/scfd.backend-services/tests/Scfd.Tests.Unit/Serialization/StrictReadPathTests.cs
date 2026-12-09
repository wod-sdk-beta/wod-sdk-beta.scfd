using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;

namespace Scfd.Tests.Unit.Serialization;

/// <summary>Each read beside a schema, and each lenient stored read with a fallback, takes the one-name value and refuses the
/// comma-combined one on the path it already had for an unreadable value.</summary>
public sealed class StrictReadPathTests
{
    [Fact]
    public void ListingRead_ShouldReturnNoProjection_WhenAnEnumValueCombinesNames()
    {
        ListingProjection.Read(Listing("apartment"))!.Property.Type.Should().Be(ListingPropertyType.Apartment);

        ListingProjection.Read(Listing("apartment,cottage")).Should().BeNull();
    }

    [Fact]
    public void TagsParse_ShouldReturnNoAnswer_WhenAValueTheRepairCannotReachCombinesNames()
    {
        // A repeated property name stops the repair pass, so the strict read alone decides.
        PostTagsDefinition.Parse(Tags("\"listing\"")).Should().NotBeNull();

        PostTagsDefinition.Parse(Tags("\"listing\",\"subjectType\":\"listing,none\"")).Should().BeNull();
    }

    [Fact]
    public void ExtractionParse_ShouldReturnNoAnswer_WhenAValueTheRepairCannotReplaceCombinesNames()
    {
        const string One = """{"status":"present","claims":[{"evidence":"q","value":{"billingType":"separate"}}]}""";

        RentalTermEvidence.Parse(Rental(One), "", 0).Reason.Should().NotBe("The model returned an invalid rental-terms document.");
        PostExtractionDefinitions.Parse<RentalTermsAnswer>(Rental(One)).Should().NotBeNull();

        PostExtractionDefinitions.Parse<RentalTermsAnswer>(Rental(One.Replace("separate", "separate,partial"))).Should().BeNull();
    }

    [Fact]
    public void RentalTermsParse_ShouldRejectTheDocument_WhenAStatusCombinesNames()
    {
        var (answer, reason) = RentalTermEvidence.Parse(Rental("""{"status":"absent,present","claims":[]}"""), "", 0);

        answer.Should().BeNull();
        reason.Should().Be("The model returned an invalid rental-terms document.");
    }

    [Fact]
    public void StoredEvent_ShouldReadNoOccurrence_WhenItsPrecisionCombinesNames()
    {
        const string Occurrence = """{"starts":"2026-12","ends":null,"precisionLevel":"month","certaintyType":"estimated","evidence":"in December"}""";

        StoredEventExtraction.Read(true, "runway", Occurrence)!.First.Should().NotBeNull();

        var combined = StoredEventExtraction.Read(true, "runway", Occurrence.Replace("\"month\"", "\"year,month\""))!;
        combined.First.Should().BeNull();
        combined.Format.Should().Be("runway");
    }

    [Theory]
    [InlineData("listing", PostType.Listing)]
    [InlineData("Event", PostType.Event)]
    [InlineData("listing,event", PostType.Other)]
    public void StoredKind_ShouldReadOneName_AndCombinedNamesAsOther(string stored, PostType expected) =>
        ProcessedAnswerText.StoredKind(stored).Should().Be(expected);

    private static JsonElement Listing(string kind) => JsonSerializer.SerializeToElement(new
    {
        schema = PostEnvelopeConstants.ListingSchema,
        property = new { type = kind },
        unit = new { },
        mapping = new { sourceSchema = "native@1", version = "1" },
    });

    private static string Tags(string subjectType) =>
        $$"""{"subjectType":{{subjectType}},"domains":[],"topics":["rent"],"about":"a","timeframeType":"upcoming","items":1,"language":"en","confidence":0.5,"titleEn":"t","flags":[]}""";

    private static string Rental(string utilitiesOrDeposit)
    {
        const string Unknown = """{"status":"unknown","claims":[]}""";
        var utilities = utilitiesOrDeposit.Contains("billingType") ? utilitiesOrDeposit : Unknown;
        var deposit = utilitiesOrDeposit.Contains("billingType") ? Unknown : utilitiesOrDeposit;

        return $$"""{"deposit":{{deposit}},"minimumStay":{{Unknown}},"advanceRent":{{Unknown}},"utilities":{{utilities}}}""";
    }
}
