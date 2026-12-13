using System.Xml;
using System.Xml.Linq;
using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

internal static class RichBody
{
    internal static bool IntroducesImages(string? body, string? before = null)
    {
        return Sources(body).Except(Sources(before), StringComparer.Ordinal).Any();
        static IEnumerable<string> Sources(string? value)
        {
            if (!RichDocument.IsRich(value)) return [];
            try { return RichDocument.Read(value!, 32000, true, out _, out _).Descendants("img")
                .Select(x => (string?)x.Attribute("src")).OfType<string>().Where(x => x != RichDocument.LegacyImage).ToArray(); }
            catch (Exception e) when (e is XmlException or FormatException or ArgumentException) { return []; }
        }
    }
    internal static string Text(string? body, int limit, bool optional = false, bool legacyAllowed = false, bool expectLegacy = false)
    {
        if (!RichDocument.IsRich(body)) return LmsError.Text(body, limit, optional);
        try
        {
            var doc = RichDocument.Read(body!, limit, legacyAllowed, out var hasLegacy, out var hasContent);
            if (hasLegacy != expectLegacy) throw LmsError.Invalid("ارجاع تصویر قبلی معتبر نیست.");
            if (!hasContent) return LmsError.Text(null, limit, optional);
            return RichDocument.Prefix + doc.ToString(SaveOptions.DisableFormatting);
        }
        catch (Exception e) when (e is FormatException or XmlException or ArgumentException)
        { throw LmsError.Invalid("ساختار یا اندازهٔ متن و تصویر معتبر نیست."); }
    }
}
