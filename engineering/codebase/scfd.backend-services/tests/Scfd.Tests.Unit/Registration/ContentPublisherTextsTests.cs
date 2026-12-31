using System.Globalization;
using AwesomeAssertions;
using Scfd.Tests.Unit.ContentPackages;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Unit.Registration;

/// <summary>The publisher list in the reader's language: a stored translation, else the English text.</summary>
public sealed class ContentPublisherTextsTests
{
    private readonly FakeRegistrationBroker registry = new(SystemUtcClock.Instance);
    private readonly MemoryContentPublisherTextRepository texts = new();

    [Theory]
    [InlineData(null, false)]
    [InlineData("ru", true)]
    [InlineData("ru-RU", true)]
    [InlineData("uz", false)]
    public async Task GetAllContentPublishers_ShouldAnswerTheReadersText_WhenOneIsStored(string? culture, bool isTranslated)
    {
        await registry.PublisherKeyAsync("market.example");
        await registry.PublisherKeyAsync("fair.example");
        var english = (await registry.GetAllContentPublishersAsync()).ValueOrThrow();
        texts.Rows.Add(new ContentPublisherTextModel(english[0].Id, "ru", "Рынок."));

        var listed = await GetAllAsync(culture);

        listed.Should().BeEquivalentTo([english[0] with { Description = isTranslated ? "Рынок." : english[0].Description }, english[1]],
            options => options.WithStrictOrdering());
    }

    private async Task<IReadOnlyList<ContentPublisherDto>> GetAllAsync(string? culture)
    {
        var handler = new ContentSourcesRequestHandler(registry, new ContentSourceCapabilitiesResolver(new SourceReaders([])), texts);
        var query = new ContentPublisherGetAllQuery(new Caller(IsOperator: true, TenantId: null), culture is null ? null : new CultureInfo(culture));

        return (await handler.HandleAsync(query, CancellationToken.None))
            .Should().BeOfType<AppResult<IReadOnlyList<ContentPublisherDto>>.Success>().Subject.Data;
    }
}
