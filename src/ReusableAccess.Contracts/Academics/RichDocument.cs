using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ReusableAccess.Contracts;

/// <summary>Versioned rich body. Never use input as raw HTML; only render the validated tree.</summary>
public static partial class RichDocument
{
    public const string Prefix = "RA-RICH-1\n";
    public const string LegacyImage = "ra-legacy-image";
    public const int MaxLength = 140_000, MaxImageBytes = 32_000, MaxImageTotal = 56_000, MaxImages = 3;
    private static readonly HashSet<string> Tags = new("p h2 h3 h4 strong em u s sub sup span a ul ol li blockquote br figure figcaption img table thead tbody tfoot tr th td hr".Split(' '), StringComparer.Ordinal);
    private static readonly HashSet<string> StyleTags = new("p h2 h3 h4 span li td th".Split(' '), StringComparer.Ordinal);
    [GeneratedRegex(@"\A(?:#[0-9a-fA-F]{3}(?:[0-9a-fA-F]{3})?|(?:rgb|hsl)\([0-9.,% ]{3,42}\))\z", RegexOptions.CultureInvariant)]
    private static partial Regex Color();
    [GeneratedRegex(@"\A(?:[89]|[1-5][0-9]|6[0-4])px\z", RegexOptions.CultureInvariant)]
    private static partial Regex Size();
    [GeneratedRegex(@"\Awidth:(?:100|[1-9][0-9]?(?:\.[0-9]{1,2})?|0\.(?:[1-9][0-9]?|0[1-9]))%\z", RegexOptions.CultureInvariant)]
    private static partial Regex ImageWidth();

    public static bool IsRich(string? body) => body?.StartsWith(Prefix, StringComparison.Ordinal) == true;
    public static XElement Read(string body, int textLimit, bool legacyAllowed, out bool hasLegacy, out bool hasContent)
    {
        hasLegacy = false; hasContent = false;
        if (!IsRich(body) || body.Length > MaxLength) throw Bad();
        using var input = new StringReader(body[Prefix.Length..]);
        using var reader = XmlReader.Create(input, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxLength });
        // Bound depth before loading or walking a tree from an untrusted request.
        while (reader.Read()) if (reader.Depth > 28) throw Bad();
        using var again = new StringReader(body[Prefix.Length..]);
        using var second = XmlReader.Create(again, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxLength });
        var root = XDocument.Load(second, LoadOptions.PreserveWhitespace).Root ?? throw Bad();
        if (root.Name != "doc" || root.HasAttributes) throw Bad();
        var elements = 0; var text = 0; var images = 0; var imageBytes = 0;
        foreach (var n in root.DescendantNodes())
        {
            if (n is XText t && n is not XCData) { text += t.Value.Length; hasContent |= !string.IsNullOrWhiteSpace(t.Value); continue; }
            if (n is not XElement e || e.Name.NamespaceName.Length != 0 || !Tags.Contains(e.Name.LocalName) || ++elements > 4000) throw Bad();
            var tag = e.Name.LocalName;
            if (tag is "img" or "br" or "hr" && e.Nodes().Any()) throw Bad();
            foreach (var a in e.Attributes())
            {
                if (a.Name.NamespaceName.Length != 0) throw Bad();
                var v = a.Value;
                var valid = a.Name.LocalName switch
                {
                    "dir" => StyleTags.Contains(tag) && v is "rtl" or "ltr",
                    "lang" => StyleTags.Contains(tag) && v is "fa" or "en" or "ar",
                    "style" => StyleTags.Contains(tag) ? ValidStyle(v) :
                        (tag == "img" || tag == "figure" && (string?)e.Attribute("class") == "image") && ImageWidth().IsMatch(v),
                    "class" => tag == "figure" && v is "image" or "table",
                    "href" => tag == "a" && SafeLink(v),
                    "alt" => tag == "img" && v.Length <= 250,
                    "src" => tag == "img" && (v == LegacyImage || v.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal)),
                    "colspan" or "rowspan" => tag is "td" or "th" && v.Length <= 2 && int.TryParse(v, out var span) && span is >= 1 and <= 40,
                    "start" => tag == "ol" && v.Length <= 4 && int.TryParse(v, out var start) && start is >= 1 and <= 9999,
                    _ => false
                };
                if (!valid) throw Bad();
            }
            if (tag != "img") continue;
            if (++images > MaxImages + (legacyAllowed ? 1 : 0)) throw Bad();
            var src = (string?)e.Attribute("src") ?? throw Bad();
            if (src == LegacyImage)
            {
                if (hasLegacy || !legacyAllowed) throw Bad();
                hasLegacy = true;
            }
            else
            {
                var bytes = Convert.FromBase64String(src["data:image/jpeg;base64,".Length..]);
                imageBytes += bytes.Length;
                if (bytes.Length > MaxImageBytes || imageBytes > MaxImageTotal || !ValidJpeg(bytes)) throw Bad();
            }
            hasContent = true;
        }
        if (text > textLimit || images - (hasLegacy ? 1 : 0) > MaxImages) throw Bad();
        return root;
    }

    private static bool SafeLink(string value) => value.Length <= 1000 && !value.Any(char.IsControl) &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto";

    private static bool ValidStyle(string value)
    {
        if (value.Length > 180) return false;
        foreach (var raw in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = raw.Split(':', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2) return false;
            if (!(parts[0] switch
            {
                "text-align" => parts[1] is "left" or "right" or "center" or "justify",
                "font-size" => Size().IsMatch(parts[1]),
                "font-family" => parts[1] is "Vazirmatn" or "Amiri" or "Noto Naskh Arabic" or "Noto Sans Arabic" or "Noto Kufi Arabic",
                "color" or "background-color" => Color().IsMatch(parts[1]),
                _ => false
            })) return false;
        }
        return true;
    }

    private static bool ValidJpeg(byte[] b)
    {
        if (b.Length < 20 || b[0] != 255 || b[1] != 216 || b[^2] != 255 || b[^1] != 217) return false;
        for (var i = 2; i + 4 < b.Length;)
        {
            if (b[i++] != 255) return false;
            var marker = b[i++];
            if (marker == 255) { i--; continue; }
            if (marker == 218 || marker == 217) return false;
            var size = b[i] * 256 + b[i + 1];
            if (size < 2 || i + size > b.Length) return false;
            if (marker is 192 or 193 or 194)
                return size >= 8 && b[i + 2] == 8 && (b[i + 3] * 256 + b[i + 4]) is > 0 and <= 1024 &&
                    (b[i + 5] * 256 + b[i + 6]) is > 0 and <= 1024;
            i += size;
        }
        return false;
    }

    private static FormatException Bad() => new("ساختار، اندازهٔ متن یا تصویرِ درون متن معتبر نیست.");
}
