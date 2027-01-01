using System.Xml;
using System.Xml.Linq;
using WoD.Sdk.Beta.Be.Files.Content;

namespace WoD.Sdk.Beta.Be.Eca.Logos;

/// <summary>Checks the content of a declared logo: a well-formed SVG document of plain shapes.</summary>
/// <remarks>Described in <c>packages/Abstractions/README.md</c>.</remarks>
public static class LogoChecks
{
    private const string SvgNamespace = "http://www.w3.org/2000/svg";

    private static readonly HashSet<string> Elements = new(StringComparer.Ordinal) { "svg", "title", "g", "path", "rect", "circle" };

    private static readonly HashSet<string> Attributes = new(StringComparer.Ordinal)
    {
        "id", "viewBox", "width", "height", "transform", "d", "rx", "cx", "cy", "r",
        "fill", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
    };

    /// <summary>Checks a declared logo's content.</summary>
    /// <param name="logo">The logo.</param>
    /// <returns>The first failure; null when the logo passes or has no content to read (its spec check says so).</returns>
    public static string? FailureOf(FileContentSpec? logo)
    {
        if (logo is null || logo.Content.IsEmpty)
            return null;

        XDocument document;

        try
        {
            using var stream = new MemoryStream(logo.Content.ToArray());
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            document = XDocument.Load(reader);
        }
        catch (XmlException exception)
        {
            return $"Supply the logo as a well-formed SVG document: {exception.Message}";
        }

        if (document.Root is not { } root || root.Name != XName.Get("svg", SvgNamespace))
            return $"Supply the logo with an svg root element in the {SvgNamespace} namespace.";

        bool isPlain = !document.DescendantNodes().OfType<XProcessingInstruction>().Any()
            && document.Descendants().All(element => element.Name.NamespaceName == SvgNamespace && Elements.Contains(element.Name.LocalName)
                && element.Attributes().All(IsPlain));

        return isPlain ? null : "Supply the logo without a script, a link or any other element or attribute outside the plain SVG shapes.";
    }

    // A url() value can load from another host, and a CSS escape can spell its name.
    private static bool IsPlain(XAttribute attribute)
    {
        return attribute.IsNamespaceDeclaration
            || attribute.Name.NamespaceName.Length == 0 && Attributes.Contains(attribute.Name.LocalName)
            && !attribute.Value.Contains("url(", StringComparison.OrdinalIgnoreCase) && !attribute.Value.Contains('\\');
    }
}
