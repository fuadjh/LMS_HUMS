using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Web.Academics;

internal static class LearningUi
{
    private static readonly string[] Ordinals = ["اول", "دوم", "سوم", "چهارم", "پنجم", "ششم", "هفتم", "هشتم", "نهم", "دهم"];
    internal static string Ordinal(int zeroBased) => zeroBased is >= 0 and < 10 ? Ordinals[zeroBased] : $"شمارهٔ {LmsPage.Fa(zeroBased + 1)}";
    internal static int Percent(int completed, int total) => total <= 0 ? 0 : (int)Math.Round(100m * completed / total, MidpointRounding.AwayFromZero);
    internal static string Label(LearningKind kind) => kind switch
    {
        LearningKind.Video => "ویدئو", LearningKind.Pdf => "جزوه PDF", LearningKind.Audio => "صوت",
        LearningKind.Image => "تصویر", LearningKind.Text => "متن", _ => "فایل"
    };
    internal static string Icon(LearningKind kind) => kind switch
    {
        LearningKind.Video => "play", LearningKind.Pdf => "pdf", LearningKind.Audio => "audio", LearningKind.Image => "image", _ => "text"
    };
    internal static string Default(LearningKind kind) => $"/learning/{(kind == LearningKind.LegacyFile ? "text" : kind.ToString().ToLowerInvariant())}.svg";
    internal static string File(Guid id) => $"/bff/lms/files/{id:D}";
    internal static string Cover(LearningThumbnail thumb) => thumb.CoverId is { } cover ? File(cover) : Default(thumb.Kind);
    internal static string Offer(Guid id, string view, bool draft = false)
        => $"/lms/offer/{id:D}/{view}?tab=content" + (draft ? "&draft=true" : "");
    internal static string Study(Guid id, string view, Guid lesson, Guid? material = null, bool draft = false) =>
        $"/lms/offer/{id:D}/{view}/learn/{lesson:D}" + (material is { } m ? $"/{m:D}" : "") + (draft ? "?draft=true" : "");
    internal static string Clip(Guid offering, string view, VideoRange range, string back) => Study(offering, view, range.LessonId, range.MaterialKey)
        + FormattableString.Invariant($"?start={range.StartSecond}&end={range.EndSecond}&version={range.FileId:D}&back={back}");
    internal static string Discuss(Guid offering, Guid reminder) => $"/lms/offer/{offering:D}/student?tab=discussion&share={reminder:D}";
    internal static string Time(int seconds)
    {
        seconds = Math.Max(0, seconds);
        return seconds >= 3600 ? FormattableString.Invariant($"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}")
            : FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
    }
    internal static bool TryTime(string? input, out int seconds)
    {
        seconds = 0;
        if (input is null || input.Length > 12) return false;
        var normalized = string.Concat(input.Trim().Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c));
        var parts = normalized.Split(':');
        if (parts.Length is < 2 or > 3 || parts.Any(p => p.Length is 0 or > 2 || !p.All(char.IsAsciiDigit))) return false;
        var values = parts.Select(p => int.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if (values[^1] > 59 || parts.Length == 3 && values[^2] > 59) return false;
        seconds = (parts.Length == 3 ? values[0] * 3600 : 0) + values[^2] * 60 + values[^1];
        return seconds <= 86400;
    }
}
