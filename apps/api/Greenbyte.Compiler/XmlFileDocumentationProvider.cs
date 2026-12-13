using System.Globalization;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Greenbyte.Compiler;

/// <summary>Читает XML-документацию сборки (Greenbyte.Sdk.xml) и отдаёт её Roslyn по идентификатору символа.</summary>
internal sealed class XmlFileDocumentationProvider : DocumentationProvider
{
    private readonly string _path;
    private readonly Dictionary<string, string> _members = new(StringComparer.Ordinal);

    public XmlFileDocumentationProvider(string path)
    {
        _path = path;
        try
        {
            foreach (var m in XDocument.Load(path).Descendants("member"))
                if (m.Attribute("name")?.Value is { } name)
                    _members[name] = m.ToString();
        }
        catch (Exception)
        {
            // документация необязательна: без неё подсказки просто будут без описаний
        }
    }

    protected override string? GetDocumentationForSymbol(string documentationMemberID, CultureInfo preferredCulture,
        CancellationToken cancellationToken = default) =>
        _members.TryGetValue(documentationMemberID, out var xml) ? xml : null;

    public override bool Equals(object? obj) => obj is XmlFileDocumentationProvider other && other._path == _path;
    public override int GetHashCode() => _path.GetHashCode();
}
