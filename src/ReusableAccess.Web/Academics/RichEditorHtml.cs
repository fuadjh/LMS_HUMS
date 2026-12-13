using System.Text;
using System.Text.Encodings.Web;
using System.Xml;
using System.Xml.Linq;
using ReusableAccess.Contracts;

namespace ReusableAccess.Web.Academics;

internal static class RichEditorHtml
{
    private static string Esc(string? s) => HtmlEncoder.Default.Encode(s ?? "");
    internal static string Read(string? body, Guid? image)
    {
        if (RichDocument.IsRich(body))
        {
            var root = RichDocument.Read(body!, 32000, image.HasValue, out _, out _);
            var b = new StringBuilder();
            foreach (var node in root.Nodes()) Write(b, node, image);
            return b.ToString();
        }
        if (body?.StartsWith(StudyText.Prefix, StringComparison.Ordinal) != true)
            return string.Join("", (body ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(s => $"<p dir=\"rtl\">{Esc(s)}</p>"));
        var blocks = StudyText.Read(body);
        if (!StudyText.Valid(blocks)) throw new FormatException();
        return string.Concat(blocks.Select(block => block.Kind switch
        {
            "image" when image.HasValue => $"<figure class=\"image\"><img src=\"{LearningUi.File(image.Value)}\" alt=\"{Esc(block.Text)}\"><figcaption>{Esc(block.Text)}</figcaption></figure>",
            "image" => throw new FormatException(),
            "math" => $"<p dir=\"ltr\">\\({Esc(block.Text)}\\)</p>",
            _ => $"<p dir=\"{block.Direction}\" style=\"text-align:{block.Align}\"><span style=\"font-size:{block.Size}px{LegacyColor(block.Color)}\">{Esc(block.Text).Replace("&#xA;", "<br>").Replace("\n", "<br>")}</span></p>"
        }));
    }
    private static string LegacyColor(string color) => color switch
    { "blue" => ";color:#2164b1", "red" => ";color:#ac2542", "green" => ";color:#197646", _ => "" };
    private static void Write(StringBuilder b, XNode node, Guid? image)
    {
        if (node is XText text) { b.Append(Esc(text.Value)); return; }
        if (node is not XElement e) return;
        var tag = e.Name.LocalName;
        b.Append('<').Append(tag);
        foreach (var attr in e.Attributes())
        {
            var value = attr.Value;
            if (attr.Name == "src" && value == RichDocument.LegacyImage)
            {
                if (!image.HasValue) continue;
                value = LearningUi.File(image.Value);
            }
            b.Append(' ').Append(attr.Name.LocalName).Append("=\"").Append(Esc(value)).Append('"');
        }
        b.Append('>');
        if (tag is "br" or "img" or "hr") return;
        foreach (var child in e.Nodes()) Write(b, child, image);
        b.Append("</").Append(tag).Append('>');
    }
}
