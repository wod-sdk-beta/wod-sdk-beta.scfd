using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Anons;
using WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;

namespace ScfdAdapters.Tests.Unit.Sources;

/// <summary>A source timestamp without an offset is Tashkent time, whatever zone the host runs in.</summary>
[Collection(HostTimeZoneCollection.Name)]
public sealed class HostTimeZoneTests : IDisposable
{
    private const string Written = "2026-10-14T16:27:28";

    private static readonly DateTimeOffset Instant = new(2026, 10, 14, 11, 27, 28, TimeSpan.Zero);

    private readonly string? _zone = Environment.GetEnvironmentVariable("TZ");

    public HostTimeZoneTests()
    {
        Enter("Pacific/Auckland");
    }

    public void Dispose()
    {
        Enter(_zone);
    }

    [Fact]
    public async Task Afisha_ShouldReadTashkentTime_WhenTheTimestampNamesNoOffset()
    {
        const string url = "https://www.afisha.uz/ru/fashion/2026/10/14/fashline-26";

        (await PublishedAsync(new AfishaCaptureReader(), url, "text/html", $"""
            <html lang='ru'><head><link rel='canonical' href='{url}'><meta property='article:published_time' content='{Written}'>
            </head><body><article><h1>Designers Showcase</h1><p>National garments.</p></article></body></html>
            """)).Should().Be(Instant);
    }

    [Fact]
    public async Task Anons_ShouldReadTashkentTime_WhenTheTimestampNamesNoOffset()
    {
        const string url = "https://anons.uz/ru/events/designer-market";

        (await PublishedAsync(new AnonsCaptureReader(), url, "text/html", $$"""
            <html lang="ru"><head><link rel="canonical" href="{{url}}"><meta property="article:published_time" content="{{Written}}">
            <script type="application/ld+json">{"@graph":[{"@type":"Event","startDate":"2026-10-31"}]}</script></head>
            <body><div class="section-container"><h1>Designer market</h1></div></body></html>
            """)).Should().Be(Instant);
    }

    [Theory]
    [InlineData(Written)]
    [InlineData("2026-10-14T16:27:28+05:00")]
    [InlineData("2026-10-14T11:27:28Z")]
    public async Task Joymee_ShouldReadTheSameInstant_WhateverOffsetTheTimestampNames(string posted)
    {
        (await PublishedAsync(new JoymeeCaptureReader(), "https://api.joymee.uz/api/v1/announcement/1842/", "application/json", $$"""
            {"id":1842,"title":"Apartment for rent","description":"Synthetic apartment listing","status":1,"category":4,
             "deal_type":2,"property_type":1,
             "region":{"id":59,"name":"Toshkent"},"ads_at":"{{posted}}"}
            """)).Should().Be(Instant);
    }

    private static async Task<DateTimeOffset?> PublishedAsync(
        ICaptureReader reader,
        string url,
        string contentType,
        string content)
    {
        var result = await reader.ReadAsync(new()
        {
            RequestUrl = new Uri(url), FinalUrl = new Uri(url), StatusCode = 200, ContentType = contentType,
            Body = Encoding.UTF8.GetBytes(content), FetchedAtUtc = new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero),
        });

        return result.Should().BeOfType<Result<CaptureReadResult>.Success>().Which.Value.Captures.Single().PublishedAtUtc;
    }

    private static void Enter(string? zone)
    {
        Environment.SetEnvironmentVariable("TZ", zone);
        TimeZoneInfo.ClearCachedData();
    }
}

/// <summary>Runs alone: the host's zone is one setting of the whole process.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostTimeZoneCollection
{
    internal const string Name = "Host time zone";
}
