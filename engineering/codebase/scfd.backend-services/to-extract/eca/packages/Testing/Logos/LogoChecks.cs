using System.Xml;
using System.Xml.Linq;
using WoD.Sdk.Beta.Be.Files.Content;

namespace WoD.Sdk.Beta.Be.Eca.Testing.Logos;

/// <summary>Checks the content of a declared logo: a well-formed SVG document that runs no script.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Testing/README.md</c>.</remarks>
public static class LogoChecks
{
    private const string SvgNamespace = "http://www.w3.org/2000/svg";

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

        return document.Descendants().Any(element => element.Name.LocalName == "script")
            || document.Descendants().Attributes().Any(attribute => attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase))
            ? "Supply the logo without a script element or an event handler attribute."
            : null;
    }
}
