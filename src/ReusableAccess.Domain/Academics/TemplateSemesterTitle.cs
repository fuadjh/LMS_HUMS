using System.Globalization;
using ReusableAccess.Domain.Identity;

namespace ReusableAccess.Domain.Academics;

public static class TemplateSemesterTitle
{
    public const int MaxLength = 180;
    private const string PersianDigits = "۰۱۲۳۴۵۶۷۸۹";

    // Design semester, not the term of the offering/assignment built from the template.
    public static string Label(DateTimeOffset now)
    {
        var tehran = JalaliTime.InTehran(now);
        var calendar = new PersianCalendar();
        var month = calendar.GetMonth(tehran);
        var year = calendar.GetYear(tehran) - (month <= 3 ? 1 : 0);
        var season = month switch { >= 7 and <= 10 => "مهرماه", >= 4 and <= 6 => "تابستان", _ => "بهمن‌ماه" };
        return $"{season}-{new string(year.ToString("0000", CultureInfo.InvariantCulture).Select(c => PersianDigits[c - '0']).ToArray())}";
    }

    public static bool TryStamp(string? input, DateTimeOffset now, out string title)
    {
        title = "";
        var name = input?.Trim() ?? "";
        if (name.Length is 0 or > MaxLength || name.Any(char.IsControl)) return false;
        name = BaseTitle(name);
        if (name.Length == 0) return false;
        var stamped = $"{name} · {Label(now)}";
        if (stamped.Length > MaxLength) return false;
        title = stamped;
        return true;
    }

    // Recognize previously saved names, without rewriting any history or stripping arbitrary hyphens.
    // Used for editor inputs as well as the actual title of a new assignment made from a template.
    public static string BaseTitle(string value)
    {
        while (true)
        {
            var separator = value.LastIndexOf('·');
            if (separator <= 0 || !IsSemester(value[(separator + 1)..])) return value;
            var name = value[..separator].TrimEnd();
            if (name.Length == 0) return value;
            value = name;
        }
    }

    private static bool IsSemester(string suffix)
    {
        var text = IdentityRules.NormalizeDigits(suffix.Trim());
        var split = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (split is ["مهر" or "بهمن" or "تابستان", var year]) return CalendarYear(year);
        return text.Split('-') is ["مهرماه" or "مهر‌ماه" or "بهمن‌ماه" or "بهمنماه" or "تابستان", var stampedYear]
            && CalendarYear(stampedYear);
    }

    private static bool CalendarYear(string year) => year.Length == 4 && year.All(char.IsAsciiDigit)
        && int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value is >= 1300 and <= 1600;
}
