using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.PostExtraction;

/// <summary>The answer schemas of <c>extract-event</c> and <c>extract-listing</c>, from the answer records.</summary>
public sealed class PostExtractionDefinitionsTests
{
    [Fact]
    public void EventSchema_ShouldKeepLanguagesOptional_AndDisallowUnknownFields()
    {
        var schema = Parse(PostExtractionDefinitions.EventSchema);

        schema["additionalProperties"]!.GetValue<bool>().Should().BeFalse();
        Names(schema["required"]).Should().BeEquivalentTo("name", "editionLabel", "occurrences", "place", "organizer", "formatType", "accessType",
            "prices", "registration", "participation", "status", "relation", "fashion", "flags");
        var occurrence = schema["properties"]!["occurrences"]!["items"]!;
        Names(occurrence["required"]).Should().BeEquivalentTo("starts", "ends", "precisionLevel", "certaintyType", "evidence");
        Names(occurrence["properties"]!["certaintyType"]!["enum"]).Should().Equal("stated", "estimated");
        Names(schema["properties"]!["name"]!["required"]).Should().BeEquivalentTo("en", "original");
        Names(schema["properties"]!["place"]!["required"]).Should().BeEquivalentTo("venue", "city", "country");
        Names(schema["properties"]!["languages"]!["items"]!["required"]).Should().BeEquivalentTo("code", "evidence");
        Names(schema["properties"]!["fieldEvidence"]!["required"]).Should().BeEquivalentTo("name", "place", "formatType", "accessType", "status");
        Names(schema["properties"]!["languages"]!["type"]).Should().Equal("array");
        Names(schema["properties"]!["fieldEvidence"]!["type"]).Should().Equal("object");
        foreach (var (field, quote) in schema["properties"]!["fieldEvidence"]!["properties"]!.AsObject())
            Names(quote!["type"]).Should().Equal(["string"], "{0} is left empty without a quote", field);
    }

    [Fact]
    public void EventParse_ShouldReadAnEmptyQuoteAsNoQuote()
    {
        const string Answer = """
            {"name":{"en":"Poetry evening","original":null},"editionLabel":null,"occurrences":[],
             "place":{"venue":"Teplo Store","city":null,"country":null},"organizer":null,"formatType":"other","accessType":"free",
             "prices":[],"registration":{"opens":null,"deadline":null,"link":null},"participation":[],"status":"scheduled",
             "relation":{"roleType":"announcement","changes":[],"status":null},"fashion":null,"flags":[],"languages":[],
             "fieldEvidence":{"name":"","place":"Teplo Store","formatType":" ","accessType":"","status":""}}
            """;
        var corpus = new ExtractionCorpus("Poetry evening\nTeplo Store", 40);
        var tags = new ExtractionTags("event", [new PostTagsDomain("events", true)], null, "upcoming", null);

        var checkedAnswer = PostExtractionValidation.ValidateEvent(PostExtractionDefinitions.Parse<ExtractEventAnswer>(Answer)!, corpus, tags);
        var empty = PostExtractionValidation.ValidateEvent(
            PostExtractionDefinitions.Parse<ExtractEventAnswer>(Answer.Replace("\"place\":\"Teplo Store\",\"formatType\"",
                "\"place\":\"\",\"formatType\""))!, corpus, tags);

        checkedAnswer.Flags.Should().BeEmpty("an entry left empty is no quote, not a wrong one");
        var quotes = checkedAnswer.Answer.GetProperty("fieldEvidence");
        quotes.GetProperty("place").GetString().Should().Be("Teplo Store");
        foreach (var field in new[] { "name", "formatType", "accessType", "status" })
            quotes.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Null, "{0} holds no empty quote", field);
        checkedAnswer.Answer.TryGetProperty("languages", out _).Should().BeFalse();
        empty.Flags.Should().BeEmpty();
        empty.Answer.TryGetProperty("fieldEvidence", out _).Should().BeFalse("no entry holds a quote");
    }

    [Fact]
    public void ListingParse_ShouldReadAnOmittedFactAsUnknown_AndStoreItAsNull()
    {
        var answer = Parse(FullListing);
        var item = answer["item"]!.AsObject();
        foreach (var name in new[] { "yearBuilt", "rooms", "floor", "floors", "ceilingM", "building" })
            item.Remove(name);
        item["areaM2"] = new JsonObject();
        item["bathrooms"]!.AsObject().Remove("count");
        answer["location"] = new JsonObject();

        var parsed = PostExtractionDefinitions.Parse<ExtractListingAnswer>(answer.ToJsonString());

        parsed.Should().NotBeNull();
        parsed!.Flags.Should().BeEmpty();
        parsed.Item.Rooms.Should().BeNull();
        parsed.Item.AreaM2.Should().Be(new ListingAreas(null, null, null));
        parsed.Item.Bathrooms.Should().Be(new ListingBathrooms(null, ListingBathroomType.Separate));
        parsed.Location.Should().Be(new ListingLocation(null, null, null));
        var stored = PostExtractionValidation.ValidateListing(parsed, new ExtractionCorpus("Kvartira\nIjara", 15), new ExtractionTags("listing",
            [new PostTagsDomain("real-estate", true)], null, "evergreen", null)).Answer;
        stored.GetProperty("item").GetProperty("rooms").ValueKind.Should().Be(JsonValueKind.Null);
        stored.GetProperty("location").GetProperty("city").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void EventSchema_ShouldAllowTheRegisteredSchemaWithoutLanguages()
    {
        var schema = Parse(PostExtractionDefinitions.EventSchema);
        var useCase = new UseCaseModel
        {
            Key = "extract-event", PromptMode = PromptMode.Versioned, KeepOutputs = true, OutputSchema = schema.ToJsonString(),
        };
        PostExtractionBroker.IsCompatible(useCase).Should().BeTrue();

        schema["properties"]!.AsObject().Remove("fieldEvidence");
        PostExtractionBroker.IsCompatible(useCase with { OutputSchema = schema.ToJsonString() }).Should().BeTrue();

        schema["properties"]!.AsObject().Remove("languages");
        PostExtractionBroker.IsCompatible(useCase with { OutputSchema = schema.ToJsonString() }).Should().BeTrue();

        schema["properties"]!.AsObject().Remove("formatType");
        PostExtractionBroker.IsCompatible(useCase with { OutputSchema = schema.ToJsonString() }).Should().BeFalse();
    }

    [Fact]
    public void EventSchema_ShouldListTheAgreedValues_WithAnUnsureWayOut()
    {
        var properties = Parse(PostExtractionDefinitions.EventSchema)["properties"]!;

        Names(properties["formatType"]!["enum"]).Should().Equal("expo", "trade-fair", "runway", "festival", "competition", "conference",
            "market", "exhibition", "workshop", "concert", "other", "unsure");
        Names(properties["accessType"]!["enum"]).Should().Equal("free", "ticketed", "application", "unknown");
        Names(properties["status"]!["enum"]).Should().Equal("scheduled", "cancelled", "postponed", "held", "unsure");
        Names(properties["participation"]!["items"]!["enum"]).Should().Equal("exhibitor", "visitor", "contestant", "speaker", "unsure");
        var relation = properties["relation"]!["properties"]!;
        Names(relation["roleType"]!["enum"]).Should().Equal("announcement", "update", "report", "mention", "unsure");
        Names(relation["changes"]!["items"]!["enum"]).Should().Equal("dates", "place", "price", "program", "registration", "deadline",
            "results", "status", "unsure");
        Names(relation["status"]!["enum"]).Should().Contain(["cancelled", "postponed", "sold-out", "withdrawn"]);
        var fashion = properties["fashion"]!;
        Names(fashion["type"]).Should().Contain("null", "the block is empty outside style-fashion");
        Names(fashion["properties"]!["segments"]!["items"]!["enum"]).Should().Equal("apparel", "textile", "accessories", "jewelry",
            "footwear", "handmade", "beauty", "unsure");
    }

    [Fact]
    public void ListingSchema_ShouldRequireEveryFieldItDoesNotOmit_WithTheVersionTwoGroups()
    {
        var schema = Parse(PostExtractionDefinitions.ListingSchema);
        var properties = schema["properties"]!;

        schema["additionalProperties"]!.GetValue<bool>().Should().BeFalse();
        Names(schema["required"]).Should().BeEquivalentTo("title", "categoryPath", "propertyType", "invalidReasonType", "offerType", "price", "item",
            "furnishedType", "apartmentAmenities", "nearbyAmenities", "location", "landmarks", "author", "noAgents", "relation", "rentalTerms",
            "acceptedTenants", "excludedTenants", "urgent", "flags");
        Names(properties["offerType"]!["enum"]).Should().Equal("rent", "sale", "rent-or-sale", "exchange", "rent-to-own", "unsure");
        Names(properties["propertyType"]!["enum"]).Should().Equal("apartment", "house", "room", "bed-space", "commercial", "land", "basement", "unsure", null);
        Names(properties["invalidReasonType"]!["enum"]).Should().Equal("not-a-property", "multi-listing", null);
        Names(properties["furnishedType"]!["enum"]).Should().Equal("yes", "partly", "no", "unknown", "unsure");
        Names(properties["author"]!["required"]).Should().Equal("type");
        Names(properties["author"]!["properties"]!["type"]!["enum"]).Should().Equal("owner", "agent", "agency", "developer", "management-company",
            "unknown", "unsure");
        Names(properties["price"]!["required"]).Should().BeEquivalentTo("amount", "currencyType", "periodType", "negotiable", "evidence");
        Names(properties["price"]!["properties"]!["currencyType"]!["enum"]).Should().Equal("usd", "uzs", "unsure");
        Names(properties["price"]!["properties"]!["periodType"]!["enum"]).Should().Equal("hour", "night", "day", "week", "month", "year", "unsure", null);
        Names(properties["price"]!["properties"]!["basisType"]!["enum"]).Should().Equal("per-square-meter", null);
        var space = properties["space"]!;
        space["type"]!.GetValue<string>().Should().Be("object");
        Names(space["required"]).Should().BeEquivalentTo("useType", "level", "commercialType");
        space["properties"]!["levelEvidence"]!["type"]!.GetValue<string>().Should().Be("string");
        Names(space["properties"]!["level"]!["enum"]).Should().Equal("basement", "semi-basement", null);
        Names(space["properties"]!["useType"]!["enum"]).Should().Equal("residential", "commercial", "mixed", null);
        Declared(properties["location"]!).Should().Equal("district", "city", "address");
        Names(properties["location"]!["required"]).Should().BeEmpty();

        var item = properties["item"]!;
        Names(item["required"]).Should().Equal("propertyType", "buildingType", "layoutType", "areaM2", "bathrooms", "renovationLevel");
        Declared(item).Should().Equal("propertyType", "buildingType", "layoutType", "areaM2", "bathrooms", "renovationLevel", "yearBuilt",
            "rooms", "floor", "floors", "ceilingM", "building");
        Declared(item["properties"]!["areaM2"]!).Should().Equal("total", "living", "kitchen");
        Names(item["properties"]!["areaM2"]!["required"]).Should().BeEmpty();
        Declared(item["properties"]!["bathrooms"]!).Should().Equal("type", "count");
        Names(item["properties"]!["bathrooms"]!["required"]).Should().Equal("type");
        Names(item["properties"]!["propertyType"]!["enum"]).Should().Equal("new-build", "secondary", "unsure", null);
        Names(item["properties"]!["renovationLevel"]!["enum"]).Should().Equal("shell", "rough-finish", "needs-renovation", "with-renovation", "euro",
            "designer", "unsure", null);
        item["properties"]!.AsObject().Select(property => property.Key).Should().NotContain(["brand", "model", "year"]);

        Names(properties["acceptedTenants"]!["items"]!["enum"]).Should().Contain(["family", "expats", "students", "animals", "unsure"]);
        Names(properties["apartmentAmenities"]!["items"]!["enum"]).Should().Contain(["air-conditioner", "washing-machine", "unsure"]);
        Names(properties["landmarks"]!["items"]!["required"]).Should().BeEquivalentTo("type", "name", "evidence");
    }

    [Fact]
    public void ListingSchema_ShouldCarryTheFiveRentalTerms_WithEvidenceAndLowercaseUnits()
    {
        var terms = Parse(PostExtractionDefinitions.ListingSchema)["properties"]!["rentalTerms"]!.AsObject();

        Names(terms["type"]).Should().Contain("null");
        Names(terms["required"]).Should().BeEquivalentTo("deposit", "advanceRent", "utilities", "minimumStay", "commission");
        foreach (var term in new[] { "deposit", "advanceRent", "utilities", "minimumStay", "commission" })
        {
            var node = terms["properties"]![term]!;
            Names(node["required"]).Should().BeEquivalentTo("status", "claims");
            Names(node["properties"]!["status"]!["enum"]).Should().Equal("unknown", "absent", "present", "conflict");
            Names(node["properties"]!["claims"]!["items"]!["required"]).Should().BeEquivalentTo("evidence", "value");
        }
        var commission = terms["properties"]!["commission"]!["properties"]!["claims"]!["items"]!["properties"]!["value"]!;
        Names(commission["required"]).Should().BeEquivalentTo("amount", "currencyType", "percent", "rentMultiple");
        Names(commission["properties"]!["currencyType"]!["enum"]).Should().Equal("usd", "uzs", "unsure", null);
        var stay = terms["properties"]!["minimumStay"]!["properties"]!["claims"]!["items"]!["properties"]!["value"]!["properties"]!["unitType"]!;
        Names(stay["enum"]).Should().Equal("hour", "night", "day", "week", "month", "year", "unsure");
    }

    [Fact]
    public void ListingSchema_ShouldHoldNoContactField_AndAllowNoOtherProperty()
    {
        var schema = Parse(PostExtractionDefinitions.ListingSchema);
        var names = new List<string>();
        var open = new List<string>();
        Walk(schema, "$", names, open);

        open.Should().BeEmpty("every object of the schema disallows other properties");
        names.Should().NotContain(name => ContactWords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)),
            "no field names a person, a phone or another contact, and none holds a registration date");
        names.Should().NotContain(["authorName", "phoneNumbers", "authorRegisteredAt", "postedAt"]);
    }

    [Fact]
    public void Variables_ShouldCarryThePostFieldsAndItsTags_AndThreeMoreForAListing()
    {
        PostExtractionDefinitions.Variables.Should().Contain(["title", "text", "dates", "place", "prices", "postedAt", "subjectType", "domains",
            "about", "timeframe", "titleEn"]);
        PostExtractionDefinitions.Variables.Should().NotContain(["attributes", "section", "seller"]);
        PostExtractionDefinitions.VariablesOf("extract-event").Should().Equal([.. PostExtractionDefinitions.Variables, "eventFormats"]);
        PostExtractionDefinitions.VariablesOf("extract-listing").Should().Equal([.. PostExtractionDefinitions.Variables, "attributes", "section", "seller"]);
        PostExtractionDefinitions.VariablesOf("post-tags").Should().BeEmpty();
        PostExtractionDefinitions.OutputSchema("extract-event").Should().Be(PostExtractionDefinitions.EventSchema);
        PostExtractionDefinitions.OutputSchema("extract-listing").Should().Be(PostExtractionDefinitions.ListingSchema);
        PostExtractionDefinitions.OutputSchema("post-tags").Should().BeNull();
    }

    [Fact]
    public void ListingRegistry_ShouldAcceptThePreviousSchema_WhileKeepingRequiredFieldsStrict()
    {
        var schema = JsonNode.Parse(PostExtractionDefinitions.ListingSchema)!;
        var properties = schema["properties"]!.AsObject();
        var useCase = new UseCaseModel
        {
            Key = PostExtractionConstants.ListingUseCase, Description = "Listings", PromptMode = PromptMode.Versioned,
            KeepOutputs = true, OutputSchema = schema.ToJsonString(),
        };
        PostExtractionBroker.IsCompatible(useCase).Should().BeTrue();

        properties.Remove("space");
        properties["price"]!["properties"]!.AsObject().Remove("basisType");
        var kinds = properties["propertyType"]!["enum"]!.AsArray();
        kinds.Remove(kinds.Single(kind => kind?.GetValue<string>() == "basement"));
        PostExtractionBroker.IsCompatible(useCase with { OutputSchema = schema.ToJsonString() }).Should().BeTrue();

        properties.Remove("offerType");
        PostExtractionBroker.IsCompatible(useCase with { OutputSchema = schema.ToJsonString() }).Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldAcceptAFullListingAnswer()
    {
        var parsed = PostExtractionDefinitions.Parse<ExtractListingAnswer>(FullListing)!;

        parsed.Should().NotBeNull();
        parsed.Flags.Should().BeEmpty();
        parsed.PropertyType.Should().Be(ListingType.Apartment);
        parsed.OfferType.Should().Be(ListingOfferType.RentOrSale);
        parsed.Price!.CurrencyType.Should().Be(ListingCurrencyType.Usd);
        parsed.Item.AreaM2.Should().Be(new ListingAreas(54.5m, 30m, 9m));
        parsed.Item.RenovationLevel.Should().Be(ListingRenovationLevel.NeedsRenovation);
        parsed.Author.Type.Should().Be(ListingAuthorType.ManagementCompany);
        parsed.ApartmentAmenities.Should().Equal(ListingApartmentAmenityType.AirConditioner, ListingApartmentAmenityType.WashingMachine);
        parsed.Landmarks.Should().ContainSingle().Which.Type.Should().Be(ListingLandmarkType.MetroStation);
        parsed.RentalTerms!.Commission.Status.Should().Be(RentalTermStatus.Present);
        parsed.RentalTerms.Commission.Claims.Single().Value!.Percent.Should().Be(50m);
        parsed.RentalTerms.AdvanceRent.Claims.Single().Value!.Duration!.UnitType.Should().Be(ListingDurationUnitType.Month);
        JsonSerializer.Deserialize<ExtractListingAnswer>(FullListing, EvidenceWire.Options).Should().NotBeNull("the strict read takes it as written");
    }

    [Theory]
    [InlineData("author", "phone", "\"+998 90 123 45 67\"")]
    [InlineData("author", "name", "\"Ali\"")]
    [InlineData("", "authorName", "\"Ali\"")]
    [InlineData("", "phoneNumbers", "[\"+998 90 123 45 67\"]")]
    [InlineData("item", "contact", "\"@someone\"")]
    public void Parse_ShouldRejectAContactField_StrictlyAndRemoveItWithAFlagThroughTheNormalizer(
        string owner,
        string property,
        string value)
    {
        var answer = JsonNode.Parse(FullListing)!.AsObject();
        (owner.Length == 0 ? answer : answer[owner]!.AsObject())[property] = JsonNode.Parse(value);
        string json = answer.ToJsonString();

        FluentActions.Invoking(() => JsonSerializer.Deserialize<ExtractListingAnswer>(json, EvidenceWire.Options))
            .Should().Throw<JsonException>("the strict read allows no property the schema lacks");
        var parsed = PostExtractionDefinitions.Parse<ExtractListingAnswer>(json)!;
        parsed.Flags.Should().ContainSingle().Which.Should().Be(new PostTagsFlag(owner.Length == 0 ? property : $"{owner}.{property}",
            AnswerNormalizer.UnknownField, null));
        PostExtractionValidation.ValidateListing(parsed, new ExtractionCorpus("Kvartira\nIjara", 15), new ExtractionTags("listing",
            [new PostTagsDomain("real-estate", true)], null, "evergreen", null)).Answer.GetRawText().Should().NotContain("+998").And.NotContain("@someone");
    }

    [Fact]
    public void Parse_ShouldRefuseAMissingField_AndNonJson()
    {
        PostExtractionDefinitions.Parse<ExtractListingAnswer>(FullListing.Replace("\"urgent\":false,", "")).Should().BeNull();
        PostExtractionDefinitions.Parse<ExtractListingAnswer>(FullListing.Replace("\"flags\":[]", "\"x\":1")).Should().BeNull();
        PostExtractionDefinitions.Parse<ExtractListingAnswer>("not json").Should().BeNull();
    }

    [Theory]
    [InlineData("null", false)]
    [InlineData("\"6\"", false)]
    [InlineData("0", false)]
    [InlineData("6", true)]
    public void Parse_ShouldKeepTheListing_WhenTheMinimumStayCountNeedsRepair(string count, bool valid)
    {
        var payload = Parse(FullListing);
        payload["rentalTerms"]!["minimumStay"] = JsonNode.Parse($$$"""
            {"status":"present","claims":[{"evidence":"от 6 месяцев","value":{"count":{{{count}}},"unitType":"month"}}]}
            """);

        var parsed = PostExtractionDefinitions.Parse<ExtractListingAnswer>(payload.ToJsonString());

        parsed.Should().NotBeNull();
        parsed!.Price!.Amount.Should().Be(500);
        parsed.RentalTerms!.MinimumStay.Status.Should().Be(valid ? RentalTermStatus.Present : RentalTermStatus.Unknown);
        if (valid)
        {
            parsed.RentalTerms.MinimumStay.Claims.Should().ContainSingle().Which.Value!.Count.Should().Be(6);
            parsed.Flags.Should().BeEmpty();
        }
        else
        {
            parsed.RentalTerms.MinimumStay.Claims.Should().BeEmpty();
            parsed.Flags.Should().ContainSingle().Which.Should().Be(
                new PostTagsFlag("rentalTerms.minimumStay", AnswerNormalizer.InvalidMinimumStay, null));
        }
    }

    private static readonly string[] ContactWords = ["phone", "contact", "email", "mail", "telegram", "whatsapp", "viber", "handle", "registered", "realtorname", "authorname"];

    private const string FullListing = """
        {"title":"2-room flat","categoryPath":["Real estate","Rent"],"propertyType":"apartment","invalidReasonType":null,"offerType":"rent-or-sale",
         "price":{"amount":500,"currencyType":"usd","periodType":"month","negotiable":true,"evidence":"Narxi 500 USD"},
         "item":{"propertyType":"secondary","buildingType":"brick","yearBuilt":1998,"rooms":2,"layoutType":"adjacent-separate",
                 "areaM2":{"total":54.5,"living":30,"kitchen":9},"floor":3,"floors":9,"ceilingM":2.7,"bathrooms":{"count":1,"type":"separate"},
                 "renovationLevel":"needs-renovation","building":"Skyline Tower"},
         "furnishedType":"partly","apartmentAmenities":["air-conditioner","washing-machine"],"nearbyAmenities":["school","metro"],
         "location":{"district":"Chilanzar","city":"Tashkent","address":null},
         "landmarks":[{"type":"metro-station","name":"Oybek","evidence":"Oybek metro yonida"}],
         "author":{"type":"management-company"},"noAgents":true,"relation":{"roleType":"announcement","changes":[],"status":null},
         "rentalTerms":{"deposit":{"status":"present","claims":[{"evidence":"Depozit: 500 USD","value":{"amount":500,"currencyType":"usd","rentMultiple":null}}]},
                        "advanceRent":{"status":"present","claims":[{"evidence":"1 oy oldindan","value":{"amount":null,"currencyType":null,"rentMultiple":null,"duration":{"count":1,"unitType":"month"}}}]},
                        "utilities":{"status":"absent","claims":[{"evidence":"kommunal alohida","value":{"billingType":"separate"}}]},
                        "minimumStay":{"status":"unknown","claims":[]},
                        "commission":{"status":"present","claims":[{"evidence":"Komissiya 50%","value":{"amount":null,"currencyType":null,"percent":50,"rentMultiple":null}}]}},
         "acceptedTenants":["family","students"],"excludedTenants":["animals","smoking"],"urgent":false,"flags":[]}
        """;

    private static void Walk(
        JsonNode? node,
        string path,
        List<string> names,
        List<string> open)
    {
        if (node is not JsonObject json)
            return;

        if (json["properties"] is JsonObject properties)
        {
            if (json["additionalProperties"] is not JsonValue closed || closed.GetValue<bool>())
                open.Add(path);
            foreach (var (name, child) in properties)
            {
                names.Add(name);
                Walk(child, $"{path}.{name}", names, open);
            }
        }
        if (json["items"] is { } items)
            Walk(items, path + "[]", names, open);
    }

    private static JsonObject Parse(string schema)
    {
        return JsonNode.Parse(schema)!.AsObject();
    }

    private static IEnumerable<string> Declared(JsonNode node)
    {
        return node["properties"]!.AsObject().Select(property => property.Key);
    }

    private static List<string?> Names(JsonNode? node)
    {
        return node switch
        {
            JsonArray array => [.. array.Select(item => item?.GetValue<string>())],
            JsonValue value => [value.GetValue<string>()],
            _ => [],
        };
    }
}
