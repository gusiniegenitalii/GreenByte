using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Greenbyte.LanguageServer;

/// <summary>Достаёт из XML-документации символа краткое описание и описания параметров.</summary>
internal static partial class DocText
{
    public static string Summary(ISymbol symbol) => Section(symbol, "summary");

    public static string Param(ISymbol symbol, string name)
    {
        var xml = Load(symbol);
        var p = xml?.Descendants("param").FirstOrDefault(e => (string?)e.Attribute("name") == name);
        return p is null ? "" : Flatten(p);
    }

    private static string Section(ISymbol symbol, string element)
    {
        var e = Load(symbol)?.Descendants(element).FirstOrDefault();
        return e is null ? "" : Flatten(e);
    }

    private static XElement? Load(ISymbol symbol)
    {
        try
        {
            var raw = symbol.GetDocumentationCommentXml();
            return string.IsNullOrWhiteSpace(raw) ? null : XElement.Parse(raw);
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    private static string Flatten(XElement e) => Whitespace().Replace(e.Value, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
