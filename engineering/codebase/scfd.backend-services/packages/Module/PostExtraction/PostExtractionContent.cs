using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Represents the done <c>post-tags</c> answer an extraction reads: the one for the post's current title and text.</summary>
internal sealed record ExtractionTags(string SubjectType, IReadOnlyList<PostTagsDomain> Domains, string? About, string? Timeframe, string? TitleEn)
{
    /// <summary>Gets the primary node, the first when none is marked.</summary>
    internal string? Primary => Domains.FirstOrDefault(domain => domain.Primary)?.Node ?? Domains.FirstOrDefault()?.Node;
}

/// <summary>Represents what quotes are checked against: the title and the whole text, phone-scrubbed as the prompt received
/// them, of which the model read the first <see cref="Visible"/> characters, and the rendered structured variables the prompt
/// received (<see cref="Prices"/>, <see cref="Dates"/>, <see cref="Place"/>, and for a listing <see cref="Attributes"/>, the
/// <c>label: value</c> lines; <c>null</c> when the source gave none). A single captured asking price can back a listing price.</summary>
internal sealed record ExtractionCorpus(string Text, int Visible, string? Prices, string? Dates, string? Place,
    string? Attributes = null, PostPrice? ListedPrice = null)
{
    /// <summary>Initializes a corpus with no structured variables.</summary>
    internal ExtractionCorpus(string text, int visible) : this(text, visible, null, null, null, null)
    {
    }

    /// <summary>Gets the one text a rental-term check reads, so the terms of one answer may quote the title and text or the attribute
    /// lines: what the model read of the title and text, a separator no quote holds, then the attribute lines. A quote that
    /// spans the two does not appear in it as written; its length is the visible part.</summary>
    internal (string Text, int Visible) TermSource()
    {
        if (Attributes is null)
            return (Text, Visible);

        string combined = $"{Text[..Math.Min(Visible, Text.Length)]}{AttributesSeparator}{Attributes}";
        return (combined, combined.Length);
    }

    private const string AttributesSeparator = "\n\u001e\n";

    /// <summary>Gets the structured renders that exist, each a separate text a quote may come from.</summary>
    internal IEnumerable<string> Structured => new[] { Prices, Dates, Place, Attributes }.OfType<string>();
}

/// <summary>Turns a post and its tags into what the extraction prompt receives and what its quotes must come from.</summary>
internal static partial class PostExtractionContent
{
    private const int MaxPrices = 10;
    private const int MaxAttributes = 40;
    private const int MaxLine = 200;

    /// <summary>Builds the quote corpus: the title, a line break and the text, both phone-scrubbed as the prompt gets them, of which
    /// the model reads the title and the text cut to <paramref name="maxTextChars"/>, plus the <c>prices</c>, <c>dates</c> and <c>place</c> renders the prompt received,
    /// word for word: the dates leave out an estimated one, and a render that reads <c>none</c> or <c>unknown</c> is no source.
    /// <paramref name="maps"/> supplies the site's attribute lines.</summary>
    internal static ExtractionCorpus Corpus(PostEnvelope envelope, ListingFieldMaps maps, int maxTextChars)
    {
        string title = PostTagsContent.Title(envelope);
        string text = PhoneScrub.Apply(envelope.Text) ?? "";
        string cut = PostTagsContent.Cut(text, maxTextChars);
        var listed = envelope.Prices is [{ Role: PriceRole.Listed, Amount: > 0, Free: false, Min: null, Max: null } price]
            ? price : null;
        return new($"{title}\n{text}", title.Length + 1 + cut.Length, Render(Prices(envelope.Prices), "none"),
            Render(PostTagsContent.Dates(envelope.Dates), "none"), Render(PostTagsContent.Place(envelope.Location), "unknown"),
            Render(Attributes(envelope, maps), ""), listed);
    }

    /// <summary>Builds the prompt variables: the post fields <c>title</c>, <c>text</c> (phone-scrubbed, then cut), <c>sourceCategory</c>,
    /// <c>language</c>, <c>dates</c>, <c>place</c>, <c>prices</c>, <c>postedAt</c>, and the tags <c>subjectType</c>,
    /// <c>domains</c>, <c>about</c>, <c>timeframe</c>, <c>titleEn</c>; an absent value reads <c>unknown</c> or <c>none</c>.
    /// <paramref name="firstSeen"/> bounds an unknown publication date.</summary>
    internal static Dictionary<string, string?> Variables(PostEnvelope envelope, string? sourceCategory, ExtractionTags tags, int maxTextChars,
        DateTimeOffset? firstSeen = null) => new()
    {
        ["title"] = PostTagsContent.Title(envelope),
        ["text"] = PostTagsContent.Text(envelope, maxTextChars),
        ["sourceCategory"] = string.IsNullOrWhiteSpace(sourceCategory) ? "unknown" : sourceCategory.Trim(),
        ["language"] = envelope.Language?.Code ?? "und",
        ["dates"] = PostTagsContent.Dates(envelope.Dates),
        ["place"] = PostTagsContent.Place(envelope.Location),
        ["prices"] = Prices(envelope.Prices),
        ["postedAt"] = PostTagsContent.PostedAt(envelope.PostedAt, firstSeen),
        ["subjectType"] = tags.SubjectType,
        ["domains"] = tags.Domains.Count == 0 ? "none"
            : string.Join(", ", tags.Domains.OrderByDescending(domain => domain.Primary).Select(domain => domain.Node)),
        ["about"] = string.IsNullOrWhiteSpace(tags.About) ? "unknown" : tags.About,
        ["timeframe"] = tags.Timeframe ?? "unknown",
        ["titleEn"] = string.IsNullOrWhiteSpace(tags.TitleEn) ? "unknown" : tags.TitleEn,
    };

    /// <summary>Builds the prompt variables for one use case, including allowed event formats or listing details.
    /// An eval subject resolves exactly what the pass sends.</summary>
    /// <param name="useCase"><c>extract-event</c> or <c>extract-listing</c>.</param>
    /// <param name="envelope">The post's current fields.</param>
    /// <param name="maps">The host's listing field maps, which read the site's attributes and seller.</param>
    /// <param name="sourceCategory">The category hint: the source tags, else the section.</param>
    /// <param name="tags">The done tags for the post's current title and text.</param>
    /// <param name="maxTextChars">How much of the text the prompt receives.</param>
    /// <param name="firstSeen">The post's first capture, which bounds an unknown publication date.</param>
    /// <param name="section">The Post FollowUp Capture section the post came from: its catalog key, else its name; none reads empty.</param>
    internal static Dictionary<string, string?> VariablesFor(string useCase, PostEnvelope envelope, ListingFieldMaps maps, string? sourceCategory, ExtractionTags tags,
        int maxTextChars, DateTimeOffset? firstSeen = null, string? section = null)
    {
        var variables = Variables(envelope, sourceCategory, tags, maxTextChars, firstSeen);
        if (useCase == PostExtractionConstants.EventUseCase)
            variables["eventFormats"] = PostExtractionDefinitions.EventFormatDefinitions;
        else if (useCase == PostExtractionConstants.ListingUseCase)
        {
            variables["attributes"] = Attributes(envelope, maps);
            variables["section"] = Section(section);
            variables["seller"] = Seller(envelope, maps);
        }

        return variables;
    }

    /// <summary>Renders the post's own listing attributes, one <c>label: value</c> line each in the source's order and language,
    /// phone-scrubbed, when the site's map has the prompt read them (<see cref="IListingFieldMap.ShouldPromptAttributes"/>).</summary>
    internal static string Attributes(PostEnvelope envelope, ListingFieldMaps maps)
    {
        if (maps.Find(envelope) is not { Map.ShouldPromptAttributes: true } found
            || !found.Fields.TryGetProperty("attributes", out var attributes) || attributes.ValueKind != JsonValueKind.Object)
            return "";

        var lines = new List<string>();
        foreach (var attribute in attributes.EnumerateObject())
        {
            if (lines.Count >= MaxAttributes)
                break;

            string label = Line(attribute.Name), value = Line(attribute.Value.ValueKind == JsonValueKind.String ? attribute.Value.GetString() : null);

            if (label.Length == 0 && value.Length == 0)
                continue;

            lines.Add(label.Length == 0 ? value : value.Length == 0 || value == label ? label : $"{label}: {value}");
        }

        return PhoneScrub.Apply(string.Join('\n', lines)) ?? "";
    }

    /// <summary>Reads the site's own account type of the seller through the site's map (<see cref="IListingFieldMap.Seller"/>),
    /// such as <c>business</c>, <c>owner</c> or <c>unknown</c>; a source with no map reads empty. It names no person: the
    /// seller's name and registration date never reach a prompt.</summary>
    internal static string Seller(PostEnvelope envelope, ListingFieldMaps maps) =>
        maps.Find(envelope) is { } found ? found.Map.Seller(found.Fields) : "";

    /// <summary>Renders the Post FollowUp Capture section the post came from, or empty when none is known.</summary>
    internal static string Section(string? section) => Line(section);

    private static string Line(string? text) => text is null ? ""
        : PostTagsContent.Cut(Whitespace().Replace(text, " ").Trim(), MaxLine);

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    /// <summary>Renders the prices a reader mapped, one <c>role: amount[–max] currency[/per]</c> per price, or <c>none</c>.</summary>
    internal static string Prices(IReadOnlyList<PostPrice> prices) => prices.Count == 0 ? "none"
        : string.Join("; ", prices.Take(MaxPrices).Select(price =>
        {
            string amount = price.Free ? "free"
                : price.Amount is { } value ? Number(value)
                : price.Min is { } min ? $"{Number(min)}–{(price.Max is { } max ? Number(max) : "")}"
                : price.Raw?.Trim() ?? "unknown";
            string currency = string.IsNullOrWhiteSpace(price.Currency) ? "" : " " + price.Currency.Trim();
            string per = string.IsNullOrWhiteSpace(price.Per) ? "" : "/" + price.Per.Trim();
            return $"{price.Role.ToString().ToLowerInvariant()}: {amount}{currency}{per}";
        }));

    private static string? Render(string render, string absent) => render == absent ? null : render;

    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
