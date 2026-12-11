using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ReusableAccess.Contracts;

public sealed record VideoRange(Guid LessonId, Guid MaterialKey, Guid FileId, int StartSecond, int EndSecond);
public sealed record VideoReminderInput(VideoRange Range, string? Note);
public sealed record VideoReminderRow(Guid Id, VideoRange Range, string Note, string Title);
public sealed record SharedVideoRange(VideoRange Range, string Title);
public sealed record SubtitleCue(double Start, double End, string Text);

public static class StudySubtitles
{
    public const int MaxChars = 96_000;
    private static readonly Regex Timing = new(@"^\s*(?<a>(?:\d{1,2}:)?[0-5]\d:[0-5]\d[.,]\d{3})\s+-->\s+(?<b>(?:\d{1,2}:)?[0-5]\d:[0-5]\d[.,]\d{3})(?:[ \t]+[^\r\n]*)?$", RegexOptions.CultureInvariant);
    private static readonly Regex Formatting = new(@"</?(?:b|u|i|font|c|v|lang)(?:[ .][^<>\n]*)?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static SubtitleCue[] Parse(string text)
    {
        if (text.Length > MaxChars || text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            throw new FormatException("فایل زیرنویس بیش از حد بزرگ است یا نویسهٔ نامعتبر دارد.");
        var source = text.TrimStart('\ufeff').Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (source.Length == 0) return [];
        var blocks = Regex.Split(source, @"\n[ \t]*\n+");
        var cues = new List<SubtitleCue>();
        foreach (var block in blocks)
        {
            var lines = block.Trim().Split('\n');
            var first = lines[0].Trim();
            if (first is "WEBVTT" || first.StartsWith("WEBVTT ", StringComparison.Ordinal) || first == "NOTE" ||
                first.StartsWith("NOTE ", StringComparison.Ordinal) || first is "STYLE" or "REGION") continue;
            var idx = first.Contains("-->", StringComparison.Ordinal) ? 0 : 1;
            if (lines.Length <= idx + 1 || !Timing.Match(lines[idx]).Success) throw new FormatException("زمان‌بندی زیرنویس معتبر نیست.");
            var match = Timing.Match(lines[idx]);
            var a = Seconds(match.Groups["a"].Value); var b = Seconds(match.Groups["b"].Value);
            var caption = System.Net.WebUtility.HtmlDecode(Formatting.Replace(string.Join("\n", lines.Skip(idx + 1)), "")).Trim();
            if (b <= a || b > 24 * 3600 || caption.Length is 0 or > 1000 || cues.Count >= 2500)
                throw new FormatException("بازه یا متن یکی از سطرهای زیرنویس معتبر نیست.");
            cues.Add(new(a, b, caption));
        }
        if (cues.Count == 0) throw new FormatException("زیرنویس هیچ سطر زمان‌داری ندارد.");
        return cues.OrderBy(c => c.Start).ToArray();
    }
    private static double Seconds(string value)
    {
        var parts = value.Replace(',', '.').Split(':');
        return (parts.Length == 3 ? int.Parse(parts[0], CultureInfo.InvariantCulture) * 3600 : 0) +
            int.Parse(parts[^2], CultureInfo.InvariantCulture) * 60 + double.Parse(parts[^1], CultureInfo.InvariantCulture);
    }
}

public sealed record StudyTextBlock(string Kind, string Text, string Direction = "rtl", string Align = "right", string Color = "normal", int Size = 16);
public static class StudyText
{
    public const string Prefix = "RA-STUDY-TEXT-1\n";
    private static readonly JsonSerializerOptions Options = new() { MaxDepth = 6 };
    public static string Pack(StudyTextBlock[] blocks) => Prefix + JsonSerializer.Serialize(blocks);
    public static StudyTextBlock[] Read(string? body)
    {
        if (body is null || body.Length == 0) return [];
        if (!body.StartsWith(Prefix, StringComparison.Ordinal)) return [new("text", body)];
        return JsonSerializer.Deserialize<StudyTextBlock[]>(body[Prefix.Length..], Options) ?? [];
    }
    public static bool Valid(StudyTextBlock[] blocks) => blocks.Length is > 0 and <= 40 &&
        blocks.All(b => b is not null && b.Kind is ("text" or "math" or "image") && b.Text is { Length: > 0 and <= 12000 } &&
            !string.IsNullOrWhiteSpace(b.Text) && !b.Text.Contains('\0') && (b.Kind != "math" || b.Text.Length <= 300) &&
            (b.Kind != "image" || b.Text.Length <= 250) && b.Direction is ("rtl" or "ltr") &&
            b.Align is ("right" or "left" or "center") && b.Color is ("normal" or "blue" or "red" or "green") &&
            b.Size is (14 or 16 or 19 or 23)) && blocks.Sum(b => b.Text.Length) <= 12_000 && blocks.Count(b => b.Kind == "image") <= 1;
}
