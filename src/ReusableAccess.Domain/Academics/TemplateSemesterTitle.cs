using System.Globalization;
using ReusableAccess.Domain.Identity;

namespace ReusableAccess.Domain.Academics;

public static class TemplateSemesterTitle
{
    public const int MaxLength = 180;
    public const string ValidationMessage =
        "نام الگو را با نیم‌سال طراحی یا بازنگری تمام کنید؛ نمونه: پرستاری در عمل · مهر ۱۴۰۵.";

    private const string PersianDigits = "۰۱۲۳۴۵۶۷۸۹";

    public static bool TryNormalize(string? value, out string title)
    {
        title = "";
        if (!TryParts(value, out var name, out var season, out var year)) return false;

        var localizedYear = new string(year.Select(c => PersianDigits[c - '0']).ToArray());
        var normalized = $"{name} · {season} {localizedYear}";
        if (normalized.Length > MaxLength) return false;
        title = normalized;
        return true;
    }

    // The semester qualifies the template; it is not part of a new assignment's title.
    // Legacy names without a valid suffix are returned unchanged.
    public static string BaseTitle(string value)
        => TryParts(value, out var name, out _, out _) ? name : value;

    private static bool TryParts(string? value, out string name, out string season, out string year)
    {
        name = season = year = "";
        var text = value?.Trim() ?? "";
        if (text.Length is 0 or > MaxLength || text.Any(char.IsControl)) return false;
        var separator = text.LastIndexOf('·');
        if (separator <= 0) return false;

        var stem = text[..separator].TrimEnd();
        var term = IdentityRules.NormalizeDigits(text[(separator + 1)..])
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (stem.Length == 0 || term.Length != 2 ||
            term[0] is not ("مهر" or "بهمن" or "تابستان") ||
            term[1].Length != 4 || !term[1].All(char.IsAsciiDigit) ||
            !int.TryParse(term[1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ||
            parsed is < 1300 or > 1600)
            return false;

        name = stem;
        season = term[0];
        year = term[1];
        return true;
    }
}
