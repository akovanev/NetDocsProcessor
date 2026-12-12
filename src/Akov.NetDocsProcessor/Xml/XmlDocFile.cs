using System.Xml;
using System.Xml.Linq;

namespace Akov.NetDocsProcessor.Xml;

/// <summary>
/// The xml documentation file indexed by the member comment id.
/// </summary>
internal sealed class XmlDocFile
{
    private readonly Dictionary<string, XElement> _members;

    private XmlDocFile(Dictionary<string, XElement> members) => _members = members;

    public static XmlDocFile Empty { get; } = new(new Dictionary<string, XElement>());

    public static XmlDocFile Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"The xml documentation file {path} was not found.", path);

        XDocument document;
        try
        {
            document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException e)
        {
            throw new InvalidOperationException($"The xml file {path} was not deserialized correctly", e);
        }

        var members = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var elements = document.Root?.Element("members")?.Elements("member") ?? Enumerable.Empty<XElement>();

        foreach (var member in elements)
        {
            string? name = (string?)member.Attribute("name");
            if (name is not null) members.TryAdd(name, member);
        }

        return new XmlDocFile(members);
    }

    public bool TryGet(string commentId, out XElement member) => _members.TryGetValue(commentId, out member!);
}
