using System.Text;
using System.Xml;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>
/// Kullanıcının XML'inden modele giden özet: yaprak yolları, maskeli örnek değer ve tekrar sayısı. Bütçe dolarsa
/// önce soruyla ilgili alanlar kalır. İmza ve ek belge içerikleri atlanır.
/// </summary>
internal static class XmlDigest
{
    private const int MaxDepth = 64;
    private const int MaxPaths = 800;
    private const int MaxNodes = 200_000;
    private const int MaxNameChars = 100;

    private static readonly HashSet<string> Skipped = ["Signature", "UBLExtensions", "EmbeddedDocumentBinaryObject", "DigitalSignatureAttachment"];

    private sealed record Field(string Path, string Sample)
    {
        public int Count { get; set; } = 1;
        public string Line => $"{Path} = {Sample}{(Count > 1 ? $" (x{Count})" : "")}\n";
    }

    /// <param name="relevant">Soruyla ilgili UBL adları (ön eksiz).</param>
    public static string Build(string xml, int maxChars, IReadOnlySet<string> relevant)
    {
        var fields = Read(xml);
        var kept = new HashSet<Field>();
        var used = 0;
        foreach (var f in fields.OrderByDescending(f => Relevance(f.Path, relevant)))
        {
            if (used + f.Line.Length > maxChars) break;
            used += f.Line.Length;
            kept.Add(f);
        }
        var sb = new StringBuilder();
        foreach (var f in fields.Where(kept.Contains)) sb.Append(f.Line);
        if (kept.Count < fields.Count) sb.Append("… (").Append(fields.Count - kept.Count).Append(" more fields exist but are not listed)\n");
        return sb.ToString();
    }

    private static int Relevance(string path, IReadOnlySet<string> relevant)
    {
        if (relevant.Count == 0) return 0;
        var names = path.Split('/');
        var leaf = names[^1].Split('[')[0];
        var parents = names[..^1].Count(n => relevant.Contains(n[(n.IndexOf(':') + 1)..]));
        return (relevant.Contains(leaf[(leaf.IndexOf(':') + 1)..]) ? 3 : 0) + Math.Min(parents, 2);
    }

    private static List<Field> Read(string xml)
    {
        var fields = new List<Field>();
        var byPath = new Dictionary<string, Field>(StringComparer.Ordinal);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true };
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            var path = new List<string>();
            var text = new StringBuilder();
            var attributes = string.Empty;
            var nodes = 0;
            while (!reader.EOF && nodes++ < MaxNodes)
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (Skipped.Contains(reader.LocalName) || path.Count >= MaxDepth || reader.LocalName.Length > MaxNameChars) { reader.Skip(); continue; }
                    path.Add(NameOf(reader));
                    attributes = CodesOf(reader);
                    text.Clear();
                    if (reader.IsEmptyElement) Leave("(boş)");
                }
                else if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA) text.Append(reader.Value);
                else if (reader.NodeType == XmlNodeType.EndElement && path.Count > 0)
                    Leave(string.IsNullOrWhiteSpace(text.ToString()) ? null : XmlMask.Value(path[^1], text.ToString()));
                reader.Read();
            }

            void Leave(string? sample)
            {
                if (sample is not null) Add(string.Join('/', path) + attributes, sample);
                text.Clear();
                attributes = string.Empty;
                path.RemoveAt(path.Count - 1);
            }
        }
        catch (XmlException) { /* bozuk XML: okunabilen kısım yeter */ }
        return fields;

        void Add(string path, string sample)
        {
            if (byPath.TryGetValue(path, out var known)) { known.Count++; return; }
            if (fields.Count >= MaxPaths) return;
            fields.Add(byPath[path] = new Field(path, sample));
        }
    }

    private static string NameOf(XmlReader r) => r.NamespaceURI switch
    {
        "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" => "cbc:" + r.LocalName,
        "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2" => "cac:" + r.LocalName,
        "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2" => "ext:" + r.LocalName,
        _ => r.Depth == 0 ? "n1:" + r.LocalName : r.LocalName,
    };

    private static string CodesOf(XmlReader r)
    {
        var sb = new StringBuilder();
        foreach (var name in XmlMask.CodeAttributes)
            if (r.GetAttribute(name) is { Length: > 0 and < 20 } v) sb.Append("[@").Append(name).Append("='").Append(v).Append("']");
        return sb.ToString();
    }
}
