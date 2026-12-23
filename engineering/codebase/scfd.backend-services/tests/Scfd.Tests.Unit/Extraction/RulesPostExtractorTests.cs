using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Unit.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Extraction;

/// <summary>Checks deterministic extraction and schema mapping from offline fixtures.</summary>
public sealed class RulesPostExtractorTests
{
    [Fact]
    public async Task Extract_ShouldMapPublishedProductOffersWithoutTreatingThemAsEventTickets()
    {
        var capture = new Capture
        {
            ExternalKey = "item-1", Url = "https://source.example/item-1", RequestUrl = "https://source.example/item-1",
            FinalUrl = "https://source.example/item-1", Body = "fixture"u8.ToArray(), ContentProjection = "product",
            CapturedAtUtc = DateTimeOffset.UtcNow,
            Structured = [JsonSerializer.SerializeToElement(new Dictionary<string, object?>
            {
                ["@type"] = "Product", ["name"] = "Desk", ["description"] = "Oak desk",
                ["offers"] = new { price = 700, priceCurrency = "USD", seller = new { name = "Public seller" }, areaServed = new { name = "Tashkent" }, url = "https://source.example/item-1" },
            })],
        };

        PostEnvelope post = (await new RulesPostExtractor().ExtractAsync(capture, new())).Data();

        post.Type.Should().Be(PostType.Listing);
        post.Prices.Should().ContainSingle().Which.RoleType.Should().Be(PriceRoleType.Listed);
        post.Prices[0].Amount.Should().Be(700);
        post.Prices[0].Currency.Should().Be("USD");
        post.Author!.Name.Should().Be("Public seller");
        post.Location!.Mentions.Should().Contain(mention => mention.Text == "Tashkent");
        post.Links.Should().OnlyContain(link => link.Type == PostLinkType.Site);
        post.Dates.Should().BeEmpty();
        post.Extras.ContainsKey("event").Should().BeFalse();
    }

    [Fact]
    public async Task Extract_ShouldKeepNativeFieldsAndTagsSeparateFromMappedCategories_AndNormalizeUnicodePhoneSeparators()
    {
        var capture = new Capture
        {
            ExternalKey = "fixture", Url = "https://source.uz/event", RequestUrl = "https://source.uz/event",
            FinalUrl = "https://source.uz/event", CapturedAtUtc = DateTimeOffset.UtcNow,
            Body = "event"u8.ToArray(), ContentProjection = "event", Locale = "ru",
            Warnings = ["fixture_warning"],
            Structured =
            [
                JsonSerializer.SerializeToElement(new { reader = "page", title = "Fair", text = "First paragraph.\nТелефон: (+998) 71−205−1414.",
                    sourceTags = new[] { "выставка", "iteca", "выставка" },
                    sourceFields = new { schema = "fixture.material.v1", parserVersion = "fixture@2", fields = new { customField = "retained" } } }),
            ],
        };

        var post = (await new RulesPostExtractor().ExtractAsync(capture, new())).Data();

        post.Contacts.Should().ContainSingle().Which.Value.Should().Be("+998712051414");
        post.Contacts[0].Raw.Should().Be("(+998) 71−205−1414");
        post.SourceTags.Should().Equal("выставка", "iteca");
        post.Tags.Should().BeEmpty();
        post.Text.Should().Contain("paragraph.\nТелефон");
        post.Flags.Should().Contain("source_warning:fixture_warning");
        post.Extras["source"].GetProperty("fields").GetProperty("customField").GetString().Should().Be("retained");
        post.FieldSources["sourceTags"].TierLevel.Should().Be(ExtractionTierLevel.Deterministic);
        post.Extraction.RulesVersion.Should().Be("rules@5");
    }

    [Theory]
    [InlineData("(+44) 20−7946−0123", "+442079460123")]
    [InlineData("(00998) 71–205–1414", "+998712051414")]
    [InlineData("71 205 14 14", "+998712051414")]
    public async Task Extract_ShouldPreserveParenthesizedInternationalPrefixes(string raw, string normalized)
    {
        var read = await new PageCaptureReader().ReadAsync(CaptureReaderTests.Document(
            "<html><main><p>Phone: " + raw + "</p></main></html>", "https://source.uz/event"));
        var post = (await new RulesPostExtractor().ExtractAsync(read.Data().Captures.Single(), new())).Data();

        post.Contacts.Should().ContainSingle().Which.Value.Should().Be(normalized);
        post.Contacts[0].Raw.Should().Be(raw);
    }

    [Fact]
    public async Task Extract_ShouldMapEventFieldsWithoutAnAiProvider()
    {
        var read = await new JsonLdEventReader().ReadAsync(CaptureReaderTests.Document("""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"https://mstar.uz/event/17",
              "name":"The concert","description":"An event with tickets.","startDate":"2026-11-03T19:00:00+05:00",
              "endDate":"2026-11-03T22:00:00+05:00","organizer":{"name":"Mstar"},
              "location":{"name":"Hall","address":{"addressLocality":"Tashkent","streetAddress":"Main road"}},
              "offers":{"price":"150000","priceCurrency":"UZS","url":"https://mstar.uz/tickets/17"},
              "image":"/poster.jpg"}</script></html>
            """, "https://mstar.uz/event/17"));
        var result = await new RulesPostExtractor().ExtractAsync(read.Data().Captures[0], new());

        result.IsSuccess.Should().BeTrue();
        var post = result.Data();
        post.Schema.Should().Be("wod.post.v1");
        post.Type.Should().Be(PostType.Event);
        post.Title.Should().Be("The concert");
        post.Dates.Should().Contain(date => date.RoleType == DateRoleType.Start && date.Value == "2026-11-03T19:00:00+05:00");
        post.Prices[0].Amount.Should().Be(150000);
        post.Location!.Mentions.Should().Contain(place => place.Type == LocationType.City && place.Text == "Tashkent");
        post.Media[0].Url.Should().Be("https://mstar.uz/poster.jpg");
        post.Extras["event"].GetProperty("schema").GetString().Should().Be("wod.event.v1");
        post.Extras["event"].GetProperty("starts").GetProperty("precisionLevel").GetString().Should().Be("second");
        post.FieldSources["prices"].TierLevel.Should().Be(ExtractionTierLevel.Deterministic);
        post.Extraction.Ai.Should().BeNull();
        var mapped = post.Extras["event"];
        mapped.GetProperty("organizer").GetProperty("name").GetString().Should().Be("Mstar");
        mapped.GetProperty("mapping").GetProperty("rules").GetString().Should().Be("rules@5");
        mapped.GetProperty("mapping").GetProperty("parser").GetString().Should().Be("schema.org.event");
        mapped.GetProperty("place").GetProperty("mentions").EnumerateArray()
            .Should().Contain(mention => mention.GetProperty("type").GetString() == "city", "enums travel as camelCase strings");
        mapped.GetProperty("offers")[0].EnumerateObject().Where(property => property.Value.ValueKind == JsonValueKind.Number)
            .Select(property => property.Name).Should().NotContain("role");
    }

    [Fact]
    public void Map_ShouldLeaveTheOrganizerEmpty_WhenOnlyABylineOrPublisherIsKnown()
    {
        var envelope = new PostEnvelope
        {
            Type = PostType.Event, Title = "Fashion week", Author = new() { Name = "Staff writer" },
            PostedAt = new() { Value = "2026-09-02T08:13:47.0000000+00:00", PrecisionLevel = DatePrecisionLevel.Second, TimeZone = "UTC" },
            Extraction = new() { NormVersion = "norm@1", RulesVersion = "rules@4" },
        };

        var mapped = EventSchemaMapper.Map(envelope)!.Value;

        mapped.GetProperty("organizer").ValueKind.Should().Be(JsonValueKind.Null);
        mapped.GetProperty("postedAt").GetProperty("value").GetString().Should().StartWith("2026-09-02");
        mapped.GetProperty("postedAt").GetProperty("precisionLevel").GetString().Should().Be("second");
        mapped.TryGetProperty("classification", out _).Should().BeFalse();
        mapped.GetProperty("kind").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void Map_ShouldCarryTheEventKind_AndNoVerdict()
    {
        var envelope = new PostEnvelope
        {
            Type = PostType.Event, Title = "Runway show", FormatType = "runway",
            Extraction = new() { NormVersion = "norm@1", RulesVersion = "rules@4" },
        };

        var mapped = EventSchemaMapper.Map(envelope)!.Value;

        mapped.GetProperty("kind").GetString().Should().Be("runway");
        mapped.TryGetProperty("classification", out _).Should().BeFalse("relevance is each subscriber's call from the tags");
    }

    [Fact]
    public async Task Extract_ShouldPreserveAllDayAndMonthPrecision()
    {
        var post = await ExtractEvent("""{"@type":"Event","name":"Exhibition","startDate":"2026-11","endDate":"2026-12-03"}""");

        post.Dates.Single(date => date.RoleType == DateRoleType.Start).PrecisionLevel.Should().Be(DatePrecisionLevel.Month);
        post.Dates.Single(date => date.RoleType == DateRoleType.Start).Value.Should().Be("2026-11");
        post.Dates.Single(date => date.RoleType == DateRoleType.End).PrecisionLevel.Should().Be(DatePrecisionLevel.Day);
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("2026-13")]
    [InlineData("tomorrow")]
    public async Task Extract_ShouldLeaveInvalidOrRelativeDatesUnresolved(string date)
    {
        var post = await ExtractEvent(JsonSerializer.Serialize(new Dictionary<string, object> { ["@type"] = "Event", ["name"] = "Show", ["startDate"] = date }));

        post.Dates.Should().BeEmpty();
        post.Extras["event"].GetProperty("starts").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Extract_ShouldKeepUnknownPriceUnknownAndExplicitFreeSeparate()
    {
        var unknown = await ExtractEvent("""{"@type":"Event","name":"Show","offers":{"priceCurrency":"UZS"}}""");

        unknown.Prices.Should().BeEmpty();

        var free = await ExtractEvent("""{"@type":"Event","name":"Show","offers":{"price":"0","priceCurrency":"UZS"}}""");

        free.Prices[0].Amount.Should().Be(0);
        free.Prices[0].Free.Should().BeTrue();
    }

    [Fact]
    public async Task Extract_ShouldNormalizePhonesAsPlainE164AndNeverReadAi()
    {
        var read = await new PageCaptureReader().ReadAsync(CaptureReaderTests.Document("""
            <html lang="uz"><main><h1>Toshkent tadbiri</h1><p>Narxi 150 000 so'm. Sana 03.11.2026.</p>
            <p>Telefon +998 (90) 123-45-67, 91 765 43 21. Email INFO@example.uz.</p></main></html>
            """, "https://voyage.uz/event/1"));
        var result = await new RulesPostExtractor().ExtractAsync(read.Data().Captures[0], new()
        {
            AiModeType = AiModeType.Full, IsAiAllowed = false, IsAiWithinBudget = false,
        });
        var post = result.Data();
        post.Contacts.Should().Contain(contact => contact.Type == ContactType.Phone && contact.Value == "+998901234567");
        post.Contacts.Should().Contain(contact => contact.Type == ContactType.Phone && contact.Value == "+998917654321");
        post.Contacts.Should().Contain(contact => contact.Type == ContactType.Email && contact.Value == "info@example.uz");
        post.Prices[0].Amount.Should().Be(150000);
        post.Prices[0].Currency.Should().Be("UZS");
        post.Prices[0].RoleType.Should().Be(PriceRoleType.Mentioned);
        post.Dates.Should().Contain(date => date.Value == "2026-11-03");
        post.Language!.Code.Should().Be("uz");
        post.Extraction.TiersRun.Should().Equal(ExtractionTierLevel.Deterministic, ExtractionTierLevel.Rules);
        post.Extraction.Ai.Should().BeNull();
        post.Flags.Should().Contain("ai_skipped:capability_unavailable");
    }

    [Fact]
    public async Task Extract_ShouldReadHiddenTelLinkAndKeepUncertainLanguageUnknown()
    {
        var read = await new PageCaptureReader().ReadAsync(CaptureReaderTests.Document("<main><h1>X123</h1><a href='tel:+442071234567'>Call</a></main>"));
        var result = await new RulesPostExtractor().ExtractAsync(read.Data().Captures[0], new());

        result.Data().Contacts.Should().Contain(contact => contact.Value == "+442071234567");
        result.Data().Language!.Code.Should().Be("und");
        EventSchemaMapper.Map(result.Data()).Should().BeNull();
    }

    [Theory]
    // Thousands groups: the whole number is read, never its tail.
    [InlineData("Билеты 50.000 сум", "50000 UZS")]
    [InlineData("Narxi 1.500.000 so'm", "1500000 UZS")]
    [InlineData("Цена 150,000,000 сум", "150000000 UZS")]
    [InlineData("Вход 50 000 сум", "50000 UZS")]
    [InlineData("Вход 50,000 сум", "50000 UZS")]
    [InlineData("Narxi 1'500'000 so‘m", "1500000 UZS")]
    [InlineData("Стенд 1.500,00 €", "1500 EUR")]
    [InlineData("Stand 1,500.50 USD", "1500.5 USD")]
    [InlineData("Билет 12,50 USD", "12.5 USD")]
    [InlineData("Цена 1.50.000 сум", "")]
    [InlineData("Код 000 сум", "")]
    // Uzbek, Russian and English wording around the amount.
    [InlineData("50 000 so'mdan boshlab", "50000 UZS")]
    [InlineData("Кириш 50 000 сўм", "50000 UZS")]
    [InlineData("Вход 50 000 сумов", "50000 UZS")]
    [InlineData("300 долларов", "300 USD")]
    [InlineData("Entry is $1,500", "1500 USD")]
    [InlineData("Tickets from 20 euros", "20 EUR")]
    [InlineData("Fashion Week 2026 $50 entry", "50 USD")]
    [InlineData("100 $ 200 000 сум", "100 USD|200000 UZS")]
    // Scale words.
    [InlineData("1,5 млн сум", "1500000 UZS")]
    [InlineData("Аренда 500 тыс. сум", "500000 UZS")]
    [InlineData("500к сум", "500000 UZS")]
    [InlineData("800 ming so'm", "800000 UZS")]
    [InlineData("2 mlrd so'm", "2000000000 UZS")]
    [InlineData("1 млн 500 тыс сум", "1500000 UZS")]
    [InlineData("Депозит 5 млн 500 USD", "500 USD")]
    [InlineData("A budget of $1.5 million", "1500000 USD")]
    [InlineData("$20 к оплате", "20 USD")]
    [InlineData("1,250 млн сум", "")]
    [InlineData("Население 3 млн человек", "")]
    // Conventional units are US dollars.
    [InlineData("Аренда 300 у.е.", "300 USD")]
    [InlineData("Ijara 300 y.e.", "300 USD")]
    [InlineData("Аренда 1.200 у. е. в месяц", "1200 USD")]
    // Ranges.
    [InlineData("от 50 000 до 100 000 сум", "50000-100000 UZS")]
    [InlineData("50.000 – 150.000 сум", "50000-150000 UZS")]
    [InlineData("5-7 млн сум", "5000000-7000000 UZS")]
    [InlineData("500 тыс - 1 млн сум", "500000-1000000 UZS")]
    [InlineData("50 000 dan 100 000 so'mgacha", "50000-100000 UZS")]
    [InlineData("$300-500 per month", "300-500 USD")]
    [InlineData("2000-3000 USD", "2000-3000 USD")]
    // Month words after or before the amount.
    [InlineData("300$/мес", "300 USD")]
    [InlineData("4 000 000 сум в месяц", "4000000 UZS")]
    [InlineData("oyiga 350 USD", "350 USD")]
    [InlineData("350 USD per month", "350 USD")]
    // Phones, years, dates, times and areas are not prices.
    [InlineData("Тел. +998 90 123 45 67, вход 50 000 сум", "50000 UZS")]
    [InlineData("+998 90 123 45 67 100 USD", "100 USD")]
    [InlineData("90-123-45-67 $", "")]
    [InlineData("+998901234567 сум", "")]
    [InlineData("Tashkent Fashion Week 2026, 12-14 dekabr", "")]
    [InlineData("В 2026 500 000 сум", "500000 UZS")]
    [InlineData("В 2026 - 50 000 сум", "50000 UZS")]
    [InlineData("12.12.2026 19:30 50 000 сум", "50000 UZS")]
    [InlineData("65 м2 500 USD", "500 USD")]
    [InlineData("Дом 12-50 000 сум", "50000 UZS")]
    // A sign belongs to the number it touches; a letter or an area after it leaves the size unclear.
    [InlineData("The brand raised $2M", "2000000 USD")]
    [InlineData("Бюджет $2 млн", "2000000 USD")]
    [InlineData("Byudjet $2 mln", "2000000 USD")]
    [InlineData("A $100m deal", "100000000 USD")]
    [InlineData("$2-5M budget", "2000000-5000000 USD")]
    [InlineData("A $2B deal", "")]
    [InlineData("Аренда $100 м2", "")]
    [InlineData("Аренда $700 100 м2", "700 USD")]
    [InlineData("Дом $45 000 120 м2", "45000 USD")]
    [InlineData("Аренда $1 500 м2", "")]
    [InlineData("500$2 комнатная", "500 USD")]
    [InlineData("$100dan boshlab", "100 USD")]
    [InlineData("$700 000 сум", "")]
    // What stands beside a price is no part of it.
    [InlineData("$700 - 2 комнаты", "700 USD")]
    [InlineData("Вход $50 - 12 декабря", "50 USD")]
    [InlineData("$20-25 декабря", "20 USD")]
    [InlineData("$500 998 90 123 45 67", "500 USD")]
    [InlineData("$500 123-45-67", "500 USD")]
    [InlineData("90 123 45-67 100 $", "100 USD")]
    [InlineData("2/5/9 500$", "500 USD")]
    [InlineData("3/4/9 100 000$", "100000 USD")]
    [InlineData("3-2-4 500$", "500 USD")]
    [InlineData("Билет №5 500 000 сум", "500000 UZS")]
    [InlineData("Стенд 3х3 900 $", "900 USD")]
    [InlineData("Начало в 19-30 100 000 сум", "100000 UZS")]
    [InlineData("12-14 декабря 100 $", "100 USD")]
    [InlineData("Чиланзар 9 - 400$", "400 USD")]
    [InlineData("Показ 14.12 - 100 $", "100 USD")]
    [InlineData("Fashion Week 2026 – 3000 USD", "3000 USD")]
    [InlineData("$50 - 100 000 сум", "50 USD|100000 UZS")]
    // Compound amounts and their ranges.
    [InlineData("1 млрд 200 млн 500 тыс сум", "1200500000 UZS")]
    [InlineData("1млн500тыс сум", "1500000 UZS")]
    [InlineData("15 ming 500 so'm", "15500 UZS")]
    [InlineData("1 млн 500 сум", "")]
    [InlineData("2 тысячи 500 долларов", "")]
    [InlineData("от 1 млн до 1 млн 500 тыс сум", "1000000-1500000 UZS")]
    [InlineData("500 mingdan 1 mlngacha so'm", "500000-1000000 UZS")]
    [InlineData("300 dan 500 gacha dollar", "300-500 USD")]
    // Every spelling of the sum, in letters that look alike.
    [InlineData("100 000 sum", "100000 UZS")]
    [InlineData("100 000 cум", "100000 UZS")]
    [InlineData("100 000 cym", "100000 UZS")]
    [InlineData("100 минг сом", "100000 UZS")]
    [InlineData("100 000 сумм", "100000 UZS")]
    [InlineData("500 т. сум", "500000 UZS")]
    [InlineData("300 к сум", "300000 UZS")]
    [InlineData("Tickets from USD 50", "50 USD")]
    [InlineData("Курс USD 12 800 сум", "12800 UZS")]
    // No-break, narrow and thin spaces group like a plain one.
    [InlineData("50\u00a0000–100\u202f000 сум", "50000-100000 UZS")]
    [InlineData("1\u2009500\u2009000 so'm", "1500000 UZS")]
    public void Prices_ShouldReadTheWholeAmount_AndNothingElse(string text, string expected)
    {
        var prices = ExtractionRules.Prices(text);

        string.Join('|', prices.Select(Render)).Should().Be(expected);
        prices.Should().OnlyContain(price => price.RoleType == PriceRoleType.Mentioned, "a free text does not say which amount is asked");
    }

    [Theory]
    [InlineData("The show with music", "en", "Latn")]
    [InlineData("Концерт в Ташкенте", "ru", "Cyrl")]
    [InlineData("Кўргазма учун чипта", "uz", "Cyrl")]
    public async Task Extract_ShouldIdentifyLanguageByRules(string text, string language, string script)
    {
        var capture = CaptureReaderTests.Document("<main>" + text + "</main>");
        var read = await new PageCaptureReader().ReadAsync(capture);
        var result = await new RulesPostExtractor().ExtractAsync(read.Data().Captures[0], new());

        result.Data().Language!.Code.Should().Be(language);
        result.Data().Language!.Script.Should().Be(script);
    }

    private static string Render(PostPrice price) => price.Amount is { } amount
        ? string.Create(CultureInfo.InvariantCulture, $"{amount:0.##} {price.Currency}")
        : string.Create(CultureInfo.InvariantCulture, $"{price.Min:0.##}-{price.Max:0.##} {price.Currency}");

    private static async Task<PostEnvelope> ExtractEvent(string json)
    {
        var read = await new JsonLdEventReader().ReadAsync(CaptureReaderTests.Document(json, "https://mstar.uz/event/17", "application/ld+json"));

        return (await new RulesPostExtractor().ExtractAsync(read.Data().Captures[0], new())).Data();
    }
}
