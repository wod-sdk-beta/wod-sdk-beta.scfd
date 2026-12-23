using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.PostExtraction;

/// <summary>The evidence check and field rules: a quote outside the post makes its value unknown, flagged.</summary>
public sealed class PostExtractionValidationTests
{
    private const string Title = "Tashkent Fashion Week 2026";
    private const string Text = "Moda haftaligi 12-14 dekabr kunlari Toshkentda bo'ladi. Kirish 50 000 so'm. Ro'yxatdan o'tish 1 dekabrgacha.";

    private static readonly ExtractionTags Fashion = new("event", [new PostTagsDomain("style-fashion/womens-fashion", true)], null, "upcoming", null);
    private static readonly ExtractionTags Business = new("event", [new PostTagsDomain("business-and-finance", true),
        new PostTagsDomain("style-fashion", false)], null, "upcoming", null);
    private static readonly ExtractionTags Rental = new("listing", [new PostTagsDomain("real-estate", true)], null, "evergreen", null);

    [Fact]
    public void ValidateEvent_ShouldKeepQuotedValues_AndTurnAnUnquotedOneUnknownWithAFlag()
    {
        var answer = Event() with
        {
            Occurrences =
            [
                new("2026-12-12", "2026-12-14", DatePrecisionLevel.Day, DateCertaintyType.Stated, "12-14 dekabr"),
                new("2027-03-01", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, "1 mart"),
            ],
            Prices = [new(50_000m, "uzs", "entry", "Kirish 50 000 so'm"), new(70_000m, "UZS", "vip", "Kirish 50 000 so'm")],
            Registration = new(null, new EvidencedDate("2026-12-01", DatePrecisionLevel.Day, "1 dekabrgacha"), "https://fw.example/apply"),
        };

        var validated = PostExtractionValidation.ValidateEvent(answer, Corpus(), Fashion);
        var root = validated.Answer;

        root.GetProperty("occurrences").GetArrayLength().Should().Be(1);
        root.GetProperty("occurrences")[0].GetProperty("evidence").GetString().Should().Be("12-14 dekabr");
        root.GetProperty("prices").GetArrayLength().Should().Be(1);
        root.GetProperty("prices")[0].GetProperty("currency").GetString().Should().Be("UZS");
        root.GetProperty("registration").GetProperty("deadline").GetProperty("value").GetString().Should().Be("2026-12-01");
        validated.Flags.Should().Contain(new PostTagsFlag("occurrences", PostExtractionValidation.QuoteNotFound, null))
            .And.Contain(new PostTagsFlag("prices", PostExtractionValidation.AmountNotQuoted, "70000"));
        root.GetProperty("flags").GetArrayLength().Should().Be(validated.Flags.Count);
        validated.Role.Should().Be("announcement");
    }

    [Theory]
    [InlineData("haftaligi 12")]
    [InlineData("aftaligi 12-14")]
    [InlineData("12-14 dekabr kunlari Toshkentda bo'ladi.")]
    public void ValidateEvent_ShouldCheckQuotesOnWholeTokens(string quote)
    {
        var answer = Event() with { Occurrences = [new("2026-12-12", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, quote)] };

        var occurrences = PostExtractionValidation.ValidateEvent(answer, Corpus(), Fashion).Answer.GetProperty("occurrences");

        occurrences.GetArrayLength().Should().Be(quote.StartsWith("aftaligi", StringComparison.Ordinal) ? 0 : 1);
    }

    [Fact]
    public void ValidateEvent_ShouldKeepVerbatimEvidenceForKnownSummaryFields()
    {
        const string source = "Fashion Week at Union Hall. Buy a ticket. The exhibition was postponed.";
        var answer = Event() with
        {
            Place = new EventPlace("Union Hall", "Tashkent", null),
            FormatType = EventFormatType.Exhibition,
            AccessType = EventAccessType.Ticketed,
            Status = EventStatus.Postponed,
            FieldEvidence = new("Fashion Week", "Union Hall", "The exhibition", "A purchase is required.", "was postponed"),
        };

        var checkedAnswer = PostExtractionValidation.ValidateEvent(answer, new ExtractionCorpus(source, source.Length), Fashion);
        var quotes = checkedAnswer.Answer.GetProperty("fieldEvidence");
        quotes.GetProperty("name").GetString().Should().Be("Fashion Week");
        quotes.GetProperty("place").GetString().Should().Be("Union Hall");
        quotes.GetProperty("formatType").GetString().Should().Be("The exhibition");
        quotes.GetProperty("status").GetString().Should().Be("was postponed");
        checkedAnswer.Flags.Should().Contain(new PostTagsFlag("accessType", PostExtractionValidation.QuoteNotFound, null));
    }

    [Fact]
    public void ValidateEvent_ShouldKeepDistinctStatedLanguagesWithQuotes()
    {
        const string quote = "The show will be held in Uzbek and Russian.";
        var corpus = new ExtractionCorpus(quote, quote.Length);
        var answer = Event() with
        {
            Languages = [new("UZ", quote), new("ru", quote), new("uz", quote), new("en", "Held in English."), new("und", quote)],
        };

        var validated = PostExtractionValidation.ValidateEvent(answer, corpus, Fashion);
        var languages = validated.Answer.GetProperty("languages").EnumerateArray().ToList();

        languages.Select(language => language.GetProperty("code").GetString()).Should().Equal("uz", "ru");
        languages.Select(language => language.GetProperty("evidence").GetString()).Should().OnlyContain(value => value == quote);
        validated.Flags.Should().HaveCount(2).And.OnlyContain(flag => flag.Field == "languages");
        PostExtractionValidation.ValidateEvent(Event(), corpus, Fashion).Answer.TryGetProperty("languages", out _).Should().BeFalse();
    }

    [Fact]
    public void ValidateEvent_ShouldRefuseAQuoteBeyondWhatTheModelRead()
    {
        var answer = Event() with { Occurrences = [new("2026-12-01", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, "1 dekabrgacha")] };

        var validated = PostExtractionValidation.ValidateEvent(answer, Corpus(maxTextChars: 60), Fashion);

        validated.Answer.GetProperty("occurrences").GetArrayLength().Should().Be(0);
        validated.Flags.Should().ContainSingle(flag => flag.Field == "occurrences");
    }

    [Theory]
    [InlineData("2026", DatePrecisionLevel.Year, true)]
    [InlineData("2026-12", DatePrecisionLevel.Month, true)]
    [InlineData("2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("2026-12-12T19:00", DatePrecisionLevel.Minute, true)]
    [InlineData("2026-12", DatePrecisionLevel.Day, false)]
    [InlineData("12.12.2026", DatePrecisionLevel.Day, false)]
    [InlineData("2026-13-01", DatePrecisionLevel.Day, false)]
    public void IsDate_ShouldMatchThePrecision(string value, DatePrecisionLevel precision, bool expected)
    {
        PostExtractionValidation.IsDate(value, precision).Should().Be(expected);
    }

    [Fact]
    public void ValidateEvent_ShouldKeepTheFashionBlock_OnlyUnderAPrimaryStyleFashionDomain()
    {
        var answer = Event() with
        {
            Fashion = new([FashionSegmentType.Apparel, FashionSegmentType.Apparel, FashionSegmentType.Unsure], ["Evening Dresses", "атлас"],
                [FashionExhibitorType.Designers], FashionAudienceType.Trade),
        };

        var fashion = PostExtractionValidation.ValidateEvent(answer, Corpus(), Fashion);
        var elsewhere = PostExtractionValidation.ValidateEvent(answer, Corpus(), Business);

        var block = fashion.Answer.GetProperty("fashion");
        block.GetProperty("segments").EnumerateArray().Select(value => value.GetString()).Should().Equal("apparel", "unsure");
        block.GetProperty("garmentCategories").EnumerateArray().Select(value => value.GetString()).Should().Equal("evening-dresses");
        fashion.Flags.Should().Contain(new PostTagsFlag("fashion.segments", PostExtractionValidation.ChoseUnsure, null))
            .And.Contain(new PostTagsFlag("fashion.garmentCategories", PostTagsValidation.NotEnglish, "атлас"));
        elsewhere.Answer.GetProperty("fashion").ValueKind.Should().Be(JsonValueKind.Null, "the primary domain is business-and-finance");
    }

    [Fact]
    public void Validate_ShouldClearChangesOutsideAnUpdate_AndAddTheStatusChange()
    {
        var mention = PostExtractionValidation.ValidateEvent(Event() with
        {
            Relation = new(SubjectRoleType.Mention, [SubjectPostUpdateType.Dates], RelationStatus.Cancelled),
        }, Corpus(), Fashion).Answer.GetProperty("relation");
        var update = PostExtractionValidation.ValidateEvent(Event() with
        {
            Relation = new(SubjectRoleType.Update, [SubjectPostUpdateType.Dates], RelationStatus.Postponed),
        }, Corpus(), Fashion);

        mention.GetProperty("changes").GetArrayLength().Should().Be(0);
        mention.GetProperty("status").ValueKind.Should().Be(JsonValueKind.Null);
        update.Answer.GetProperty("relation").GetProperty("changes").EnumerateArray().Select(value => value.GetString())
            .Should().Equal("dates", "status");
        update.Role.Should().Be("update");
    }

    [Fact]
    public void Validate_ShouldRemoveContacts_FromFreeText()
    {
        var validated = PostExtractionValidation.ValidateEvent(Event() with
        {
            Organizer = "Call +998 90 123 45 67", Place = new("Expo hall, info@fw.uz", "Tashkent", "Uzbekistan"),
        }, Corpus(), Fashion);

        validated.Answer.GetProperty("organizer").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Answer.GetProperty("place").GetProperty("venue").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Answer.GetProperty("place").GetProperty("city").GetString().Should().Be("Tashkent");
        validated.Flags.Where(flag => flag.Field == "contacts").Select(flag => flag.Proposed).Should().BeEquivalentTo("organizer", "place");
        PostExtractionValidation.HasContact("Visa Fashion Week 2026").Should().BeFalse();
        PostExtractionValidation.HasContact("t.me/fashionweek").Should().BeTrue();
    }

    [Theory]
    [InlineData("Fashion Week 2026, 12.12.2026", "Fashion Week 2026, 12.12.2026")]
    [InlineData("Call +998 90 123 45 67 today", "Call … today")]
    [InlineData("Write info@fw.uz or @fashion_uz", "Write … or …")]
    [InlineData("Join t.me/fashionweek now", "Join … now")]
    [InlineData("Дизайнеры, звоните 998901234567", "Дизайнеры, звоните …")]
    public void Scrub_ShouldReplaceContacts_AndKeepTheRest(string title, string expected)
    {
        PostExtractionValidation.Scrub(title).Should().Be(expected);
        PostExtractionValidation.HasContact(PostExtractionValidation.Scrub(title)).Should().BeFalse();
    }

    [Fact]
    public void ValidateListing_ShouldCheckEachRentalTermOnItsOwn_AndKeepTheOthers()
    {
        const string text = "Сдается 2-комнатная квартира. Цена 500 USD в месяц. Депозит: 500 USD. Коммунальные включены.";
        var corpus = new ExtractionCorpus($"Квартира\n{text}", $"Квартира\n{text}".Length);
        var answer = Listing() with
        {
            Price = Ask(500m, "Цена 500 USD в месяц"),
            RentalTerms = ListingRentalTerms.Empty with
            {
                Deposit = new(RentalTermStatus.Present, [new("Депозит: 500 USD", new ListingDeposit(600m, ListingCurrencyType.Usd, null))]),
                Utilities = new(RentalTermStatus.Present, [new("Коммунальные включены", new ListingUtilities(ListingUtilitiesBillingType.Included))]),
            },
        };

        var validated = PostExtractionValidation.ValidateListing(answer, corpus, Rental);
        var notRent = PostExtractionValidation.ValidateListing(answer with { OfferType = ListingOfferType.Sale }, corpus, Rental);

        var terms = validated.Answer.GetProperty("rentalTerms");
        terms.GetProperty("deposit").GetProperty("status").GetString().Should().Be("unknown");
        terms.GetProperty("deposit").GetProperty("claims").GetArrayLength().Should().Be(0);
        terms.GetProperty("utilities").GetProperty("status").GetString().Should().Be("present");
        terms.GetProperty("commission").GetProperty("status").GetString().Should().Be("unknown");
        validated.Answer.GetProperty("price").GetProperty("currencyType").GetString().Should().Be("usd");
        validated.Flags.Should().ContainSingle(flag => flag.Field == "rentalTerms.deposit");
        notRent.Answer.GetProperty("rentalTerms").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void ValidateListing_ShouldDropAnUnquotedPrice_AndFlagUnsurePicks()
    {
        var corpus = new ExtractionCorpus("Toyota Camry\nSotiladi, narxi kelishiladi.", 40);
        var answer = Listing() with
        {
            OfferType = ListingOfferType.Unsure, Author = new(ListingAuthorType.Unsure), FurnishedType = ListingFurnishedType.Unsure,
            Price = Ask(25_000m, "narxi 25 000$") with { CurrencyType = ListingCurrencyType.Unsure },
            Item = Listing().Item with
            {
                Rooms = 2, AreaM2 = new(-5m, null, null), Floor = 400, Floors = 9, LayoutType = ListingRoomLayoutType.Unsure, Building = "Skyline Tower",
                Bathrooms = new(1, ListingBathroomType.Unsure), YearBuilt = 2019,
            },
            ApartmentAmenities = [ListingApartmentAmenityType.Balcony, ListingApartmentAmenityType.Balcony, ListingApartmentAmenityType.Unsure],
            AcceptedTenants = [ListingTenantType.Family, ListingTenantType.Unsure],
        };

        var validated = PostExtractionValidation.ValidateListing(answer, corpus, Rental);

        validated.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Answer.GetProperty("item").GetProperty("areaM2").GetProperty("total").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Answer.GetProperty("item").GetProperty("floor").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Answer.GetProperty("item").GetProperty("building").GetString().Should().Be("Skyline Tower");
        validated.Answer.GetProperty("apartmentAmenities").EnumerateArray().Select(value => value.GetString()).Should().Equal("balcony", "unsure");
        validated.Flags.Select(flag => flag.Field).Should().Contain(["offerType", "author", "furnishedType", "item.layoutType", "item.bathrooms.type",
            "apartmentAmenities", "acceptedTenants", "price"]);
    }

    [Fact]
    public void ValidateListing_ShouldFlagAnUnsureCurrencyOnAKeptPrice_AndAnAreaAboveTheTotal()
    {
        const string text = "Arenda kvartira. Narxi 500 dollar.";
        var corpus = new ExtractionCorpus($"Kvartira\n{text}", $"Kvartira\n{text}".Length);
        var answer = Listing() with
        {
            Price = new ListingAsk(500m, ListingCurrencyType.Unsure, ListingAskPeriodType.Unsure, false, "Narxi 500 dollar"),
            Item = Listing().Item with { AreaM2 = new(40m, 55m, 10m), Floor = 12, Floors = 9 },
        };

        var validated = PostExtractionValidation.ValidateListing(answer, corpus, Rental);

        validated.Answer.GetProperty("price").GetProperty("currencyType").GetString().Should().Be("unsure");
        validated.Answer.GetProperty("item").GetProperty("areaM2").GetProperty("living").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Answer.GetProperty("item").GetProperty("areaM2").GetProperty("kitchen").GetDecimal().Should().Be(10m);
        validated.Flags.Should().Contain(new PostTagsFlag("price.currencyType", PostExtractionValidation.ChoseUnsure, null))
            .And.Contain(new PostTagsFlag("price.periodType", PostExtractionValidation.ChoseUnsure, null))
            .And.Contain(new PostTagsFlag("item.areaM2.living", "an area above the total", "55"))
            .And.Contain(new PostTagsFlag("item.floor", "the floor is above the building's floors", "12"));
    }

    [Fact]
    public void ValidateListing_ShouldKeepALandmarkOnlyWithItsQuote_AndNeverAContact()
    {
        const string text = "Kvartira Oybek metro yonida. Qo'ng'iroq: Ali, 90 123 45 67.";
        var corpus = Corpus(new PostEnvelope { Title = "Kvartira", Text = text, Extraction = Stamp() });
        var answer = Listing() with
        {
            Landmarks =
            [
                new(ListingLandmarkType.MetroStation, "Oybek", "Oybek metro yonida"),
                new(ListingLandmarkType.MetroStation, "Oybek", "Oybek metro yonida"),
                new(ListingLandmarkType.Supermarket, "Korzinka", "Korzinka yonida"),
                new(ListingLandmarkType.Other, "+998 90 123 45 67", "Oybek metro yonida"),
            ],
        };

        var validated = PostExtractionValidation.ValidateListing(answer, corpus, Rental);

        validated.Answer.GetProperty("landmarks").EnumerateArray().Select(value => value.GetProperty("name").GetString()).Should().Equal("Oybek");
        validated.Flags.Should().Contain(new PostTagsFlag("landmarks", PostExtractionValidation.QuoteNotFound, null))
            .And.Contain(new PostTagsFlag("contacts", PostExtractionValidation.ContactRemoved, "landmarks"));
        corpus.Text.Should().Contain("[phone]").And.NotContain("123 45 67");
    }

    [Fact]
    public void ValidateListing_ShouldBackAnAbsentCommission_WithAQuoteCopiedFromTheAttributes()
    {
        var corpus = Corpus(new PostEnvelope
        {
            Title = "Kvartira", Text = "Сдается 2-комнатная. Цена 500 USD в месяц.", Extraction = Stamp(),
            Extras = Olx(attributes: new Dictionary<string, string> { ["Комиссионные"] = "Нет", ["Количество комнат"] = "2" }),
        });

        ListingRentalTerms Terms(string quote) => ListingRentalTerms.Empty with
        {
            Commission = new(RentalTermStatus.Absent, [new(quote, null)]),
        };

        var fromAttributes = PostExtractionValidation.ValidateListing(Listing() with { RentalTerms = Terms("Комиссионные: Нет") }, corpus, Rental);
        var elsewhere = PostExtractionValidation.ValidateListing(Listing() with { RentalTerms = Terms("Комиссионные: Да") }, corpus, Rental);
        var spanning = PostExtractionValidation.ValidateListing(Listing() with { RentalTerms = Terms("в месяц. Комиссионные: Нет") }, corpus, Rental);

        corpus.Attributes.Should().Be("Комиссионные: Нет\nКоличество комнат: 2");
        var commission = fromAttributes.Answer.GetProperty("rentalTerms").GetProperty("commission");
        commission.GetProperty("status").GetString().Should().Be("absent");
        commission.GetProperty("claims")[0].GetProperty("evidence").GetString().Should().Be("Комиссионные: Нет");
        fromAttributes.Flags.Should().NotContain(flag => flag.Field.StartsWith("rentalTerms", StringComparison.Ordinal));
        elsewhere.Answer.GetProperty("rentalTerms").GetProperty("commission").GetProperty("status").GetString().Should().Be("unknown");
        elsewhere.Flags.Should().ContainSingle(flag => flag.Field == "rentalTerms.commission");
        spanning.Answer.GetProperty("rentalTerms").GetProperty("commission").GetProperty("status").GetString().Should().Be("unknown");
    }

    [Fact]
    public void ValidateListing_ShouldAcceptAnAttributeLineAsAPriceQuote_AndStillCheckItsAmount()
    {
        var corpus = Corpus(new PostEnvelope
        {
            Title = "Kvartira", Text = "Arenda.", Extraction = Stamp(),
            Extras = Olx(attributes: new Dictionary<string, string> { ["Цена"] = "650 y.e." }),
        });

        var kept = PostExtractionValidation.ValidateListing(Listing() with { Price = Ask(650m, "Цена: 650 y.e.") }, corpus, Rental);
        var wrong = PostExtractionValidation.ValidateListing(Listing() with { Price = Ask(700m, "Цена: 650 y.e.") }, corpus, Rental);

        kept.Answer.GetProperty("price").GetProperty("evidence").GetString().Should().Be("Цена: 650 y.e.");
        wrong.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void ValidateListing_ShouldRecoverAnAskingPrice_OnlyWhenTheCapturedPriceMatches()
    {
        var sourcePrice = new PostPrice { Amount = 1700m, Currency = "USD" };
        var post = new PostEnvelope
        {
            Title = "Kvartira", Text = "Цена 1600 USD в месяц.", Extraction = Stamp(), Prices = [sourcePrice],
        };
        var ask = Listing() with { Price = Ask(1700m, "1 700 dollars") };
        var corpus = Corpus(post);

        var recovered = PostExtractionValidation.ValidateListing(ask, corpus, Rental);
        var different = PostExtractionValidation.ValidateListing(ask with { Price = Ask(1700m, "1 700 сум", ListingCurrencyType.Uzs) }, corpus, Rental);
        var rejected = PostExtractionValidation.ValidateListing(ask with { InvalidReasonType = ListingInvalidReasonType.MultiListing }, corpus, Rental);
        var ambiguous = PostExtractionValidation.ValidateListing(ask, Corpus(post with
        {
            Prices = [sourcePrice, sourcePrice with { Amount = 1600m }],
        }), Rental);
        var quoted = PostExtractionValidation.ValidateListing(ask with { Price = Ask(1600m, "Цена 1600 USD") }, corpus, Rental);

        var price = recovered.Answer.GetProperty("price");
        price.GetProperty("amount").GetDecimal().Should().Be(1700m);
        price.GetProperty("evidence").GetString().Should().Be("listed: 1700 USD");
        recovered.Flags.Should().NotContain(flag => flag.Field == "price");
        different.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        rejected.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        ambiguous.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        quoted.Answer.GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(1600m);
    }

    [Fact]
    public void ValidateListing_ShouldDropAQuotedPrice_WhenThePostOffersMultipleProperties()
    {
        const string quote = "Цена: 750 USD";
        var answer = Listing() with
        {
            InvalidReasonType = ListingInvalidReasonType.MultiListing,
            Price = new(750m, ListingCurrencyType.Usd, ListingAskPeriodType.Month, false, quote),
        };
        var corpus = new ExtractionCorpus(quote, quote.Length);

        var multiple = PostExtractionValidation.ValidateListing(answer, corpus, Rental);
        var single = PostExtractionValidation.ValidateListing(answer with { InvalidReasonType = null }, corpus, Rental);

        multiple.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        single.Answer.GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(750m);
    }

    [Theory]
    [InlineData("Комиссия 50% от месячной аренды", 50, true)]
    [InlineData("Комиссия 50% от месячной аренды", 5, false)]
    [InlineData("Агентская комиссия 0,5 месячной аренды", 50, false)]
    [InlineData("Komissiya 30 foiz", 30, true)]
    [InlineData("Комиссия 10 процентов", 10, true)]
    [InlineData("Риэлторские услуги 50%", 50, true)]
    [InlineData("Услуга риелтора 50%", 50, true)]
    [InlineData("Maklerlik haqqi 30 foiz", 30, true)]
    [InlineData("xizmat xaqi mavjud 50%", 50, true)]
    [InlineData("хизмат ҳақи бор 30 фоиз", 30, true)]
    [InlineData("Kommunal  xizmat haqi 50%", 50, false)]
    [InlineData("Комиссия 5️⃣0️⃣ %", 50, true)]
    [InlineData("Услуги 5️⃣0️⃣ % с первого месяца от стоимости квартиры", 50, true)]
    [InlineData("Услуги 50% с первого месяца от стоимости аренды", 50, true)]
    [InlineData("Коммунальные услуги 50% с первого месяца от стоимости аренды", 50, false)]
    [InlineData("Комиссия агентства — 50% от первого месяца", 50, true)]
    [InlineData("Комиссия риелтора составляет 50%", 50, true)]
    [InlineData("Маклерская: 50%", 50, true)]
    [InlineData("Риелтор хизмати 50%", 50, true)]
    [InlineData("Маклер ҳақи: 50 фоиз", 50, true)]
    [InlineData("Makler usluga 50%", 50, true)]
    [InlineData("Rieltor xizmati bor 50 foiz", 50, true)]
    [InlineData("Риелтор 50% заявок отклонил", 50, false)]
    [InlineData("xizmat haqi kamida 50%", 50, false)]
    [InlineData("Услуги 50%", 50, false)]
    [InlineData("Предоплата 50%", 50, false)]
    public void CheckListingTerms_ShouldReadAPercentCommission(string quote, int percent, bool kept)
    {
        var terms = ListingRentalTerms.Empty with
        {
            Commission = new(RentalTermStatus.Present, [new(quote, new ListingCommission(null, null, percent, null))]),
        };

        var (checkedTerms, rejected) = RentalTermEvidence.CheckListingTerms(terms, quote, quote.Length);

        checkedTerms.Commission.Status.Should().Be(kept ? RentalTermStatus.Present : RentalTermStatus.Unknown);
        rejected.Should().Equal(kept ? Array.Empty<string>() : new[] { "commission" });
    }

    [Theory]
    [InlineData("Услуги риэлтора 50% от цены/Риелторлик хизматлари нархнинг 50%", true)]
    [InlineData("Услуги риэлтора 50% от цены/Риелторлик хизматлари нархнинг 30%", false)]
    public void CheckListingTerms_ShouldKeepOneCommission_WhenRepeatedInTheSameClause(string source, bool kept)
    {
        const string quote = "Услуги риэлтора 50% от цены";
        var terms = ListingRentalTerms.Empty with
        {
            Commission = new(RentalTermStatus.Present, [new(quote, new ListingCommission(null, null, 50, null))]),
        };

        var (checkedTerms, rejected) = RentalTermEvidence.CheckListingTerms(terms, source, source.Length);

        checkedTerms.Commission.Status.Should().Be(kept ? RentalTermStatus.Present : RentalTermStatus.Unknown);
        rejected.Should().Equal(kept ? Array.Empty<string>() : new[] { "commission" });
    }

    [Theory]
    [InlineData("Без комиссии", true)]
    [InlineData("Комиссия 0%", true)]
    [InlineData("Комиссионные: Нет", true)]
    [InlineData("Комиссия не взимается", true)]
    [InlineData("Komissiya yo'q", true)]
    [InlineData("Komessiyamiz yo'q", true)]
    [InlineData("Комиссия 50%", false)]
    public void CheckListingTerms_ShouldReadAbsentCommissionWordings(string quote, bool kept)
    {
        var terms = ListingRentalTerms.Empty with { Commission = new(RentalTermStatus.Absent, [new(quote, null)]) };

        RentalTermEvidence.CheckListingTerms(terms, quote, quote.Length).Answer.Commission.Status
            .Should().Be(kept ? RentalTermStatus.Absent : RentalTermStatus.Unknown);
    }

    [Fact]
    public void CheckListingTerms_ShouldReadAmountsInLowercaseCurrencies_AndRefuseAnUnreadableUnit()
    {
        const string text = "Депозит: 500 USD. Минимум 3 месяца. Предоплата 1 месяц.";
        var terms = ListingRentalTerms.Empty with
        {
            Deposit = new(RentalTermStatus.Present, [new("Депозит: 500 USD", new ListingDeposit(500m, ListingCurrencyType.Usd, null))]),
            MinimumStay = new(RentalTermStatus.Present, [new("Минимум 3 месяца", new ListingDuration(3m, ListingDurationUnitType.Month))]),
            AdvanceRent = new(RentalTermStatus.Present, [new("Предоплата 1 месяц", new ListingAdvance(null, null, null, new ListingDuration(1m, ListingDurationUnitType.Hour)))]),
        };

        var (kept, rejected) = RentalTermEvidence.CheckListingTerms(terms, text, text.Length);

        kept.Deposit.Status.Should().Be(RentalTermStatus.Present);
        kept.MinimumStay.Status.Should().Be(RentalTermStatus.Present);
        kept.AdvanceRent.Status.Should().Be(RentalTermStatus.Unknown, "an hour unit no quote can back");
        rejected.Should().Equal("advanceRent");
    }

    [Theory]
    [InlineData("Депозит 500 тыс. сум", 500_000, true)]
    [InlineData("Депозит 500 тыс. сум", 500, false)]
    [InlineData("Narxi 1,5 mln so'm", 1.5, false)]
    [InlineData("Аренда 500к сум", 500, false)]
    [InlineData("Аренда 500к сум", 500_000, true)]
    [InlineData("Цена 300 к оплате", 300, true)]
    [InlineData("2 thousand USD", 2, false)]
    [InlineData("Narxi 1,5 mln so'm", 1_500_000, true)]
    [InlineData("50 000 so'm", 50_000, true)]
    [InlineData("50 000 so'm", 5_000, false)]
    [InlineData("Kirish bepul", 0, false)]
    public void StatesAmount_ShouldReadScaledNumbers(string quote, decimal amount, bool expected)
    {
        RentalTermEvidence.HasStatedAmount(quote, amount).Should().Be(expected);
    }

    [Theory]
    [InlineData("Narxi 800 mingdan", 800_000, true)]
    [InlineData("Narxi 800 mingga", 800_000, true)]
    [InlineData("800 minglik kvartira", 800_000, true)]
    [InlineData("800ming-dan", 800_000, true)]
    [InlineData("2,5 mlndan boshlab", 2_500_000, true)]
    [InlineData("3 millionga", 3_000_000, true)]
    [InlineData("2 mlrdgacha", 2_000_000_000, true)]
    [InlineData("1,5 milliardni", 1_500_000_000, true)]
    [InlineData("800 мингдан", 800_000, true)]
    [InlineData("5 млндан", 5_000_000, true)]
    [InlineData("2 млрд", 2_000_000_000, true)]
    [InlineData("800 mingle", 800_000, false)]
    [InlineData("800 mingdani", 800_000, false)]
    [InlineData("5 mlnx", 5_000_000, false)]
    [InlineData("5 kdan", 5_000, false)]
    [InlineData("800 mingdan", 800_000_000, false)]
    public void StatesAmount_ShouldReadUzbekSuffixedAndBillionScaleWords_AndRefuseWordsThatOnlyStartLikeThem(string quote, decimal amount, bool expected)
    {
        RentalTermEvidence.HasStatedAmount(quote, amount).Should().Be(expected);
    }

    [Theory]
    [InlineData("50.000 сум", 50_000, true)]
    [InlineData("1.500.000 сум", 1_500_000, true)]
    [InlineData("1.500.000 сум", 500_000, false)]
    [InlineData("1 млн 500 тыс", 1_500_000, true)]
    [InlineData("1 млн 500 тыс", 500_000, false)]
    [InlineData("1 млрд 200 млн 500 тыс сум", 1_200_500_000, true)]
    [InlineData("1 mln 200 ming so'm", 1_200_000, true)]
    [InlineData("от 5 до 7 млн", 5_000_000, true)]
    [InlineData("от 5 до 7 млн", 5, false)]
    [InlineData("$700 100 м2", 700, true)]
    [InlineData("$700 100 м2", 700_100, false)]
    [InlineData("$2M", 2, false)]
    [InlineData("500 т. сум", 500, false)]
    [InlineData("500 т. сум", 500_000, true)]
    [InlineData("300 к сум", 300, false)]
    [InlineData("300 к/мес", 300_000, true)]
    [InlineData("300 к оплате", 300_000, false)]
    [InlineData("65 м2 за 500 USD", 65, false)]
    [InlineData("Скидка 50%", 50, false)]
    [InlineData("listed: 300–500 USD", 500, true)]
    public void StatesAmount_ShouldReadAQuoteAsThePriceRulesDo(string quote, decimal amount, bool expected)
    {
        RentalTermEvidence.HasStatedAmount(quote, amount).Should().Be(expected);
    }

    [Theory]
    [InlineData("Депозит 50.000 сум", 50_000, "UZS", true)]
    [InlineData("Депозит 1 млн 500 тыс сум", 1_500_000, "UZS", true)]
    [InlineData("Депозит 100 000 sum", 100_000, "UZS", true)]
    [InlineData("Депозит USD 500", 500, "USD", true)]
    [InlineData("Депозит 300-500 USD", 500, "USD", false)]
    [InlineData("Депозит 500 rub", 500, null, false)]
    public void CheckTerms_ShouldReadADepositAsThePriceRulesDo(string text, decimal amount, string? currency, bool kept)
    {
        var answer = RentalTermsAnswer.Empty with
        {
            Deposit = new(RentalTermStatus.Present, [new(text, new RentalDeposit(amount, currency, null))]),
        };

        (RentalTermEvidence.CheckTerms(answer, text, text.Length).Rejected.Count == 0).Should().Be(kept);
    }

    [Fact]
    public void ValidateListing_ShouldKeepAPrice_WhoseQuoteTakesAnUzbekSuffixedScaleWord()
    {
        const string text = "Arenda kvartira. Narxi 800 mingdan.";
        var corpus = new ExtractionCorpus($"Kvartira\n{text}", $"Kvartira\n{text}".Length);

        var validated = PostExtractionValidation.ValidateListing(
            Listing() with { Price = Ask(800_000m, "Narxi 800 mingdan", ListingCurrencyType.Uzs) }, corpus, Rental);

        validated.Answer.GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(800_000m);
        validated.Flags.Should().NotContain(flag => flag.Field == "price");
    }

    [Theory]
    [InlineData("Депозит: 1 800y.e.")]
    [InlineData("Депозит: 1 800 у.е.")]
    [InlineData("Депозит 1800 у. е.")]
    [InlineData("Depozit: 1 800 y.e.")]
    [InlineData("Депозит 1800 уе")]
    public void CheckTerms_ShouldReadConventionalUnitsAsUsd(string text)
    {
        var answer = RentalTermsAnswer.Empty with
        {
            Deposit = new(RentalTermStatus.Present, [new(text, new RentalDeposit(1800m, "USD", null))]),
        };

        var (kept, rejected) = RentalTermEvidence.CheckTerms(answer, text, text.Length);

        rejected.Should().BeEmpty();
        kept.Deposit.Status.Should().Be(RentalTermStatus.Present);
    }

    [Theory]
    [InlineData("UZS")]
    [InlineData(null)]
    public void CheckTerms_ShouldRefuseAConventionalUnitClaimedAsAnotherCurrency(string? currency)
    {
        const string text = "Депозит: 1 800y.e.";
        var answer = RentalTermsAnswer.Empty with
        {
            Deposit = new(RentalTermStatus.Present, [new(text, new RentalDeposit(1800m, currency, null))]),
        };

        RentalTermEvidence.CheckTerms(answer, text, text.Length).Rejected.Should().Equal("deposit");
    }

    [Fact]
    public void CheckTerms_ShouldRefuseAPresentDeposit_WhoseConventionalUnitAmountIsWaived()
    {
        const string text = "Депозит 500 у.е. не нужен";
        var answer = RentalTermsAnswer.Empty with
        {
            Deposit = new(RentalTermStatus.Present, [new("Депозит 500 у.е.", new RentalDeposit(500m, "USD", null))]),
        };

        RentalTermEvidence.CheckTerms(answer, text, text.Length).Rejected.Should().Equal("deposit");
    }

    [Theory]
    [InlineData("Komunal to'lovlar ichida")]
    [InlineData("Kamunal to'lovlar ichida")]
    [InlineData("Kommunal to'lovlar ichida")]
    [InlineData("Комуналка включена")]
    [InlineData("Коммуналка включена")]
    public void CheckTerms_ShouldReadEveryUtilitiesSpelling(string text)
    {
        var answer = RentalTermsAnswer.Empty with
        {
            Utilities = new(RentalTermStatus.Present, [new(text, new RentalUtilities(RentalUtilitiesBillingType.Included))]),
        };

        RentalTermEvidence.CheckTerms(answer, text, text.Length).Rejected.Should().BeEmpty();
    }

    [Fact]
    public void CheckTerms_ShouldRefuseAUtilitiesQuote_WhoseWordOnlyStartsLikeTheCue()
    {
        const string text = "Komunikatsiya ichida";
        var answer = RentalTermsAnswer.Empty with
        {
            Utilities = new(RentalTermStatus.Present, [new(text, new RentalUtilities(RentalUtilitiesBillingType.Included))]),
        };

        RentalTermEvidence.CheckTerms(answer, text, text.Length).Rejected.Should().Equal("utilities");
    }

    [Fact]
    public void ValidateListing_ShouldKeepAConvertedBasementWhenTheAdvertisedLevelConflictsWithTheSidebarFloor()
    {
        const string source = "Сдаётся подвал, переделан под жильё.";
        var answer = Listing() with
        {
            Space = new(ListingSpaceUseType.Residential, ListingSpaceLevel.Basement, null, "подвал, переделан под жильё"),
        };

        var result = PostExtractionValidation.ValidateListing(answer, new ExtractionCorpus(source, source.Length), Rental);

        result.Answer.GetProperty("propertyType").GetString().Should().Be("basement");
        result.Answer.GetProperty("space").GetProperty("useType").GetString().Should().Be("residential");
        result.Answer.GetProperty("item").GetProperty("floor").ValueKind.Should().Be(JsonValueKind.Null);
        result.Flags.Should().ContainSingle(flag => flag.Field == "item.floor");
    }

    [Theory]
    [InlineData("Сдаётся квартира с подвалом", null, "подвалом")]
    [InlineData("Сдаётся квартира на третьем этаже", "Удобства: Подвал, Цоколь", "Подвал")]
    [InlineData("Продаётся отдельное помещение", "Этаж: Полуподвал", "Этаж: Полуподвал")]
    public void ValidateListing_ShouldDropAClassificationWithoutMatchingOfferedLevel(string source, string? attributes, string quote)
    {
        var answer = Listing() with
        {
            PropertyType = ListingType.Basement,
            Space = new(null, ListingSpaceLevel.Basement, null, quote),
        };

        var result = PostExtractionValidation.ValidateListing(answer,
            new ExtractionCorpus(source, source.Length, null, null, null, attributes), Rental);

        result.Answer.GetProperty("propertyType").GetString().Should().Be("unsure");
        result.Answer.TryGetProperty("space", out _).Should().BeFalse();
        result.Flags.Should().ContainSingle(flag => flag.Field == "space.level");
    }

    [Fact]
    public void ValidateListing_ShouldRecoverAnExplicitBasementLevelAndConvertedUseFromTheAd()
    {
        const string source = "Аренда: соколь\nСдаётся подвал, уй килинган оилага.";
        var answer = Listing() with { PropertyType = ListingType.Basement };

        var result = PostExtractionValidation.ValidateListing(answer, new ExtractionCorpus(source, source.Length), Rental);

        result.Answer.GetProperty("propertyType").GetString().Should().Be("basement");
        var space = result.Answer.GetProperty("space");
        space.GetProperty("useType").GetString().Should().Be("residential");
        space.GetProperty("level").GetString().Should().Be("semi-basement");
        space.GetProperty("levelEvidence").GetString().Should().Be("соколь");
    }

    [Fact]
    public void ValidateListing_ShouldRecoverTheAdvertisedCommercialSemiBasement_WithoutInventingAnOffice()
    {
        const string source = "Коммерческое помещение — цокольный этаж\nСдается под разные виды бизнеса.";
        var answer = Listing() with { PropertyType = ListingType.Commercial };

        var result = PostExtractionValidation.ValidateListing(answer, new ExtractionCorpus(source, source.Length), Rental);

        result.Answer.GetProperty("propertyType").GetString().Should().Be("basement");
        var space = result.Answer.GetProperty("space");
        space.GetProperty("level").GetString().Should().Be("semi-basement");
        space.GetProperty("useType").GetString().Should().Be("commercial");
        space.GetProperty("commercialType").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void ValidateListing_ShouldKeepASemiBasementApartmentAsAnApartment()
    {
        const string source = "Продаётся отдельная квартира, подвал переоборудован под жильё.";
        var oldAnswer = Listing();
        var answer = oldAnswer with
        {
            OfferType = ListingOfferType.Sale,
            Item = oldAnswer.Item with { Floor = 0 },
            Space = new(ListingSpaceUseType.Residential, ListingSpaceLevel.SemiBasement, null, "Этаж: Цоколь"),
        };

        var result = PostExtractionValidation.ValidateListing(answer,
            new ExtractionCorpus(source, source.Length, null, null, null, "Этаж: Цоколь\nРасположение: Жилой дом"), Rental);

        result.Answer.GetProperty("propertyType").GetString().Should().Be("apartment");
        result.Answer.GetProperty("offerType").GetString().Should().Be("sale");
        result.Answer.GetProperty("space").GetProperty("level").GetString().Should().Be("semi-basement");
        result.Answer.GetProperty("item").GetProperty("floor").GetInt32().Should().Be(0);
    }

    [Theory]
    [InlineData("Аренда 10 $ за м² ежемесячно", "10 $ за м²")]
    [InlineData("Asking USD 10 per square meter", "USD 10 per square meter")]
    [InlineData("1 kv.m uchun 10 USD", "1 kv.m uchun 10 USD")]
    public void ValidateListing_ShouldRecoverAnAreaRateBasisMissingFromTheSidebar(string source, string rate)
    {
        var corpus = new ExtractionCorpus(source, source.Length, "listed: 10 USD", null, null);

        var result = PostExtractionValidation.ValidateListing(Listing() with { Price = Ask(10, "listed: 10 USD") }, corpus, Rental);

        var price = result.Answer.GetProperty("price");
        price.GetProperty("basisType").GetString().Should().Be("per-square-meter");
        price.GetProperty("evidence").GetString().Should().Be(rate);
        price.GetProperty("periodType").GetString().Should().Be("month");
    }

    [Fact]
    public void ValidateListing_ShouldPreserveAWholeUnitPrice_AndDropAnUnquotedRate()
    {
        const string source = "Цена 500 USD; площадь 10 м².";
        var corpus = new ExtractionCorpus(source, source.Length);
        var regular = Ask(500, "Цена 500 USD");
        var result = PostExtractionValidation.ValidateListing(Listing() with { Price = regular }, corpus, Rental);
        var unsupported = PostExtractionValidation.ValidateListing(
            Listing() with { Price = regular with { BasisType = ListingPriceBasisType.PerSquareMeter } }, corpus, Rental);

        result.Answer.GetProperty("price").TryGetProperty("basisType", out _).Should().BeFalse();
        unsupported.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        unsupported.Flags.Should().ContainSingle(flag => flag.Field == "price.basisType");
    }

    [Fact]
    public void ValidateListing_ShouldKeepAPriceQuotedOnlyFromThePricesLine_AndStillCheckItsAmount()
    {
        var corpus = Corpus(new PostEnvelope
        {
            Title = "Kvartira", Text = "Arenda, narx kelishiladi.", Extraction = Stamp(),
            Prices = [new PostPrice { Amount = 800_000m, Currency = "UZS", Per = "month" }],
        });
        var kept = PostExtractionValidation.ValidateListing(Listing() with { Price = Ask(800_000m, "listed: 800000 UZS/month", ListingCurrencyType.Uzs) }, corpus, Rental);
        var wrongAmount = PostExtractionValidation.ValidateListing(Listing() with { Price = Ask(900_000m, "listed: 800000 UZS/month", ListingCurrencyType.Uzs) }, corpus, Rental);
        var elsewhere = PostExtractionValidation.ValidateListing(Listing() with { Price = Ask(800_000m, "narxi 800 ming", ListingCurrencyType.Uzs) }, corpus, Rental);

        kept.Answer.GetProperty("price").GetProperty("evidence").GetString().Should().Be("listed: 800000 UZS/month");
        wrongAmount.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        wrongAmount.Flags.Should().Contain(new PostTagsFlag("price", PostExtractionValidation.AmountNotQuoted, "900000"));
        elsewhere.Answer.GetProperty("price").GetProperty("evidence").GetString().Should().Be("listed: 800000 UZS/month");
        elsewhere.Flags.Should().NotContain(flag => flag.Field == "price");
    }

    [Fact]
    public void Corpus_ShouldHoldTheRendersThePromptReceives_AndLeaveOutEstimatesAndAbsentOnes()
    {
        var envelope = new PostEnvelope
        {
            Title = Title, Text = Text, Extraction = Stamp(),
            Dates =
            [
                new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-12", PrecisionLevel = DatePrecisionLevel.Day },
                new PostDate { RoleType = DateRoleType.End, Value = "2027-02-02", PrecisionLevel = DatePrecisionLevel.Day, CertaintyType = DateCertaintyType.Estimated },
            ],
            Prices = [new PostPrice { RoleType = PriceRoleType.Ticket, Amount = 50_000m, Currency = "UZS" }],
            Location = new PostLocation { Mentions = [new LocationMention { Text = "Tashkent", Type = LocationType.City }] },
        };

        var corpus = Corpus(envelope);
        var bare = Corpus(new PostEnvelope { Title = Title, Text = Text, Extraction = Stamp() });

        corpus.Dates.Should().Be("start: 2026-12-12");
        corpus.Prices.Should().Be("ticket: 50000 UZS");
        corpus.Place.Should().Be("Tashkent");
        corpus.Dates.Should().Be(PostExtractionContent.Variables(envelope, null, Fashion, 6000)["dates"]);
        bare.Structured.Should().BeEmpty("the renders read none and unknown");
    }

    [Fact]
    public void ValidateEvent_ShouldKeepADateQuotedFromTheDatesLine_AndRefuseAnEstimateQuotedFromIt()
    {
        var corpus = Corpus(new PostEnvelope
        {
            Title = Title, Text = Text, Extraction = Stamp(),
            Dates =
            [
                new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-12", PrecisionLevel = DatePrecisionLevel.Day },
                new PostDate { RoleType = DateRoleType.End, Value = "2027-02-02", PrecisionLevel = DatePrecisionLevel.Day, CertaintyType = DateCertaintyType.Estimated },
            ],
        });
        var answer = Event() with
        {
            Occurrences =
            [
                new("2026-12-12", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, "start: 2026-12-12"),
                new("2027-02-02", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, "end: 2027-02-02"),
            ],
        };

        var validated = PostExtractionValidation.ValidateEvent(answer, corpus, Fashion);

        validated.Answer.GetProperty("occurrences").EnumerateArray().Select(value => value.GetProperty("starts").GetString())
            .Should().Equal("2026-12-12");
        validated.Flags.Should().ContainSingle(flag => flag.Field == "occurrences").Which.Reason.Should().Be(PostExtractionValidation.QuoteNotFound);
    }

    [Theory]
    [InlineData("12-14 dekabr", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("1 dekabrgacha", "2026-12-01", DatePrecisionLevel.Day, true)]
    [InlineData("dekabrda", "2026-12", DatePrecisionLevel.Month, true)]
    [InlineData("17−18 ноября", "2026-11-17", DatePrecisionLevel.Day, true)]
    [InlineData("с декабря", "2026-12", DatePrecisionLevel.Month, true)]
    [InlineData("December 12th", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("Dec 5", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("Dec 5", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("2026-12-12", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("12.12.2026 19:00", "2026-12-12T19:00", DatePrecisionLevel.Minute, true)]
    [InlineData("Tashkent Fashion Week 2026", "2026", DatePrecisionLevel.Year, true)]
    [InlineData("Tashkent Fashion Week 2026", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("Tashkent Fashion Week 2026", "2026-12", DatePrecisionLevel.Month, false)]
    [InlineData("Moda haftaligi", "2026", DatePrecisionLevel.Year, false)]
    [InlineData("this Saturday", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("yanvarda", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("12-14 dekabr", "2026-11-20", DatePrecisionLevel.Day, false)]
    [InlineData("dekabrda", "2026-12-12", DatePrecisionLevel.Minute, true)]
    [InlineData("kun maydonida", "2026-12", DatePrecisionLevel.Month, false)]
    [InlineData("5 декабря", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("12 ноября", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("5 Dec", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("05.12.2026", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("05.12.2026", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("12-14.12.2026", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("с 28 ноября по 3 декабря", "2026-11-28", DatePrecisionLevel.Day, true)]
    [InlineData("с 28 ноября по 3 декабря", "2026-12-03", DatePrecisionLevel.Day, true)]
    [InlineData("12, 13 va 14 dekabr", "2026-12-13", DatePrecisionLevel.Day, true)]
    [InlineData("12th of December", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("5-е декабря, 19:00", "2026-12-19", DatePrecisionLevel.Day, false)]
    [InlineData("9-я неделя моды, декабрь", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("17 числа", "2026-12-17", DatePrecisionLevel.Day, true)]
    [InlineData("17 числа", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("Kirish 17 000 сум", "2026-12-17", DatePrecisionLevel.Day, false)]
    [InlineData("Вход 12 USD", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("5 декабря", "2026-05", DatePrecisionLevel.Month, false)]
    // Every day of a list is stated.
    [InlineData("12, 13, 14.12.2026", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("12, 13, 14.12.2026", "2026-12-13", DatePrecisionLevel.Day, true)]
    [InlineData("12-, 13-, 14-dekabr", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("12-, 13-, 14-dekabr", "2026-12-13", DatePrecisionLevel.Day, true)]
    [InlineData("12-dan 14-dekabrgacha", "2026-12-12", DatePrecisionLevel.Day, true)]
    [InlineData("5 va 6.12", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("5.-6.12.2026", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("с 10 до 18, 5 декабря", "2026-12-18", DatePrecisionLevel.Day, false)]
    // A day after the month.
    [InlineData("December 5, 2026", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("December 5, 2026", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("December 5th at the Hilton", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("December 5-7", "2026-12-07", DatePrecisionLevel.Day, true)]
    [InlineData("December 5, 12 artists", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("dekabrning 5-kuni", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("dekabrning 5-kuni", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("dekabr oyining 5-kuni", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("в декабре 3 показа", "2026-12-12", DatePrecisionLevel.Day, true)]
    // A stated year must match.
    [InlineData("5 декабря 2025", "2026-12-05", DatePrecisionLevel.Day, false)]
    [InlineData("5 декабря 2026 года", "2026-12-05", DatePrecisionLevel.Day, true)]
    [InlineData("05.12.2025", "2026-12-05", DatePrecisionLevel.Day, false)]
    [InlineData("2025-yil 5-dekabr", "2026-12-05", DatePrecisionLevel.Day, false)]
    [InlineData("декабрь 2025", "2026-12", DatePrecisionLevel.Month, false)]
    // A day belongs to its own month, across New Year too.
    [InlineData("31 декабря - 2 января", "2026-12-31", DatePrecisionLevel.Day, true)]
    [InlineData("31 декабря - 2 января", "2027-01-02", DatePrecisionLevel.Day, true)]
    [InlineData("31 декабря - 2 января", "2027-01-31", DatePrecisionLevel.Day, false)]
    [InlineData("31 декабря - 2 января", "2026-12-02", DatePrecisionLevel.Day, false)]
    [InlineData("31 декабря - 2 января 2027", "2027-12-31", DatePrecisionLevel.Day, false)]
    [InlineData("31 декабря - 2 января 2027", "2026-12-31", DatePrecisionLevel.Day, true)]
    [InlineData("31.12.2026 – 02.01", "2027-01-02", DatePrecisionLevel.Day, true)]
    [InlineData("Dec 28 - Jan 3", "2027-01-28", DatePrecisionLevel.Day, false)]
    [InlineData("Dec 28 - 3 Jan", "2027-01-03", DatePrecisionLevel.Day, true)]
    [InlineData("30, 31 декабря и 1 января", "2027-01-30", DatePrecisionLevel.Day, false)]
    // Money and clock times name no day.
    [InlineData("Вход $12", "2026-12-12", DatePrecisionLevel.Day, false)]
    [InlineData("Начало в 19.00", "2026-12-19", DatePrecisionLevel.Day, false)]
    [InlineData("12 декабря в 11.10", "2026-10-11", DatePrecisionLevel.Day, false)]
    [InlineData("Зал 12", "2026-12", DatePrecisionLevel.Month, false)]
    public void StatesDate_ShouldNeedADayOrMonthNumberOrNameThatMatches(string quote, string value, DatePrecisionLevel precision, bool expected)
    {
        RentalTermEvidence.HasStatedDate(quote, value, precision).Should().Be(expected);
    }

    [Fact]
    public async Task ValidateListing_ShouldNotTakeADepositInTheTextAsTheAskingPrice()
    {
        const string text = "Сдается 2-комнатная квартира. Цена договорная. Залог 300 USD.";
        var capture = new Capture
        {
            ExternalKey = "p", Url = "https://mstar.uz/p", RequestUrl = "https://mstar.uz/p", FinalUrl = "https://mstar.uz/p",
            CapturedAtUtc = DateTimeOffset.UnixEpoch, Body = Array.Empty<byte>(), ContentProjection = text, HttpStatus = 200, ContentType = "text/html",
        };
        var envelope = (await new RulesPostExtractor().ExtractAsync(capture, new ExtractionRequest())).ValueOrThrow();
        var answer = Listing() with { Price = Ask(300m, "monthly rent 300 USD") };

        var validated = PostExtractionValidation.ValidateListing(answer, Corpus(envelope), Rental);

        PostExtractionContent.Prices(envelope.Prices).Should().Be("mentioned: 300 USD");
        validated.Answer.GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null, "the only 300 USD in the post is the deposit");
        validated.Flags.Should().Contain(flag => flag.Field == "price" && flag.Reason == PostExtractionValidation.QuoteNotFound);
    }

    [Fact]
    public void ValidateEvent_ShouldDropAStatedDate_WhoseQuoteStatesNoDate()
    {
        var answer = Event() with
        {
            Occurrences = [new("2026-12-12", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, "Tashkent Fashion Week 2026")],
            Registration = new(null, new EvidencedDate("2026-12-01", DatePrecisionLevel.Day, "Moda haftaligi"), null),
        };

        var validated = PostExtractionValidation.ValidateEvent(answer, Corpus(), Fashion);

        validated.Answer.GetProperty("occurrences").GetArrayLength().Should().Be(0);
        validated.Answer.GetProperty("registration").GetProperty("deadline").ValueKind.Should().Be(JsonValueKind.Null);
        validated.Flags.Should().Contain(new PostTagsFlag("occurrences", PostExtractionValidation.DateNotQuoted, "2026-12-12"))
            .And.Contain(new PostTagsFlag("registration.deadline", PostExtractionValidation.DateNotQuoted, "2026-12-01"));
    }

    [Fact]
    public void ValidateEvent_ShouldKeepAnEstimatedDate_WhoseQuoteIsOnlyCheckedToExist()
    {
        var answer = Event() with
        {
            Occurrences = [new("2026-12-12", null, DatePrecisionLevel.Day, DateCertaintyType.Estimated, "Moda haftaligi")],
        };

        var validated = PostExtractionValidation.ValidateEvent(answer, Corpus(), Fashion);

        validated.Answer.GetProperty("occurrences").GetArrayLength().Should().Be(1);
        validated.Flags.Should().BeEmpty();
    }

    [Fact]
    public void ValidateEvent_ShouldKeepAStatedDateTheContentSourceDatesHold_WhateverItsQuote()
    {
        var corpus = Corpus(new PostEnvelope
        {
            Title = Title, Text = Text, Extraction = Stamp(),
            Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-12", PrecisionLevel = DatePrecisionLevel.Day, End = "2026-12-14" }],
        });
        var answer = Event() with
        {
            Occurrences =
            [
                new("2026-12-12", "2026-12-14", DatePrecisionLevel.Day, DateCertaintyType.Stated, Title),
                new("2026-12-13", null, DatePrecisionLevel.Day, DateCertaintyType.Stated, Title),
            ],
        };

        var validated = PostExtractionValidation.ValidateEvent(answer, corpus, Fashion);

        validated.Answer.GetProperty("occurrences").EnumerateArray().Select(value => value.GetProperty("starts").GetString())
            .Should().Equal("2026-12-12");
        validated.Flags.Should().ContainSingle().Which.Should().Be(new PostTagsFlag("occurrences", PostExtractionValidation.DateNotQuoted, "2026-12-13"));
    }

    private static ExtractionCorpus Corpus(int maxTextChars = 6000) =>
        PostExtractionContent.Corpus(new PostEnvelope
        {
            Title = Title, Text = Text, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        }, SiteListingMaps.All, maxTextChars);

    private static ExtractionCorpus Corpus(PostEnvelope envelope) => PostExtractionContent.Corpus(envelope, SiteListingMaps.All, 6000);

    private static ExtractionStamp Stamp() => new() { NormVersion = "test@1", RulesVersion = "test@1" };

    private static ExtractEventAnswer Event() => new(new EventName("Tashkent Fashion Week", "Toshkent moda haftaligi"), "2026", [],
        new EventPlace(null, "Tashkent", "Uzbekistan"), null, EventFormatType.Runway, EventAccessType.Ticketed, [],
        new EventRegistration(null, null, null), [EventParticipationType.Visitor], EventStatus.Scheduled,
        new SubjectRelation(SubjectRoleType.Announcement, [], null), null, []);

    private static ListingAsk Ask(decimal amount, string quote, ListingCurrencyType currency = ListingCurrencyType.Usd) =>
        new(amount, currency, ListingAskPeriodType.Month, false, quote);

    /// <summary>Builds the <c>extra</c> map of an OLX ad whose source fields carry the given attributes.</summary>
    private static Dictionary<string, JsonElement> Olx(Dictionary<string, string> attributes, bool? isBusiness = null) => new()
    {
        ["source"] = JsonSerializer.SerializeToElement(new
        {
            schema = "olx.ad.v1", parserVersion = "olx-html@2", fields = new Dictionary<string, object?>
            {
                ["externalId"] = "ID0", ["title"] = "Kvartira", ["attributes"] = attributes, ["isBusiness"] = isBusiness,
            },
        }),
    };

    private static ExtractListingAnswer Listing() => new("2-room flat", ["Недвижимость", "Аренда"], ListingType.Apartment, null, ListingOfferType.Rent,
        null, new ListingItem(null, null, null, 2, null, new ListingAreas(54m, null, null), 3, 9, null, new ListingBathrooms(null, null), null, null),
        ListingFurnishedType.Unknown, [], [], new ListingLocation("Chilanzar", "Tashkent", null), [], new ListingAuthor(ListingAuthorType.Owner), false,
        new SubjectRelation(SubjectRoleType.Announcement, [], null), null, [], [], false, []);
}
