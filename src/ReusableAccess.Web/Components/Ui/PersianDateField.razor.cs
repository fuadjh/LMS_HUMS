using System.Globalization;
using Microsoft.AspNetCore.Components;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Domain.Identity;

namespace ReusableAccess.Web.Components.Ui;

public partial class PersianDateField
{
    [Parameter, EditorRequired] public string Label { get; set; } = "تاریخ";
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public bool DayOnly { get; set; }
    [Parameter] public bool RequireTime { get; set; }
    [Parameter] public bool UtcClock { get; set; }
    [Parameter] public bool AllowClear { get; set; } = true;
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public TimeOnly PreferredTime { get; set; } = TimeOnly.MinValue;

    // Match the supported input years in JalaliTime.TryParseLocal.
    private const int MinYear = 1300, MaxYear = 1600;
    private static readonly string[] Months =
        ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"];
    private static readonly (string ShortName, string Name)[] Weekdays =
    [
        ("ش", "شنبه"), ("ی", "یکشنبه"), ("د", "دوشنبه"), ("س", "سه‌شنبه"),
        ("چ", "چهارشنبه"), ("پ", "پنجشنبه"), ("ج", "جمعه")
    ];

    private readonly PersianCalendar _calendar = new();
    private readonly string _fieldId = $"ra-date-{Guid.NewGuid():N}";
    private string LabelId => _fieldId + "-label";
    private string ValueId => _fieldId + "-value";
    private string TriggerLabelledBy => $"{LabelId} {ValueId}";
    private string ZoneLabel => UtcClock ? "UTC" : "تهران";
    private string DisplayValue => string.IsNullOrWhiteSpace(Value)
        ? DayOnly ? "انتخاب تاریخ" : "انتخاب تاریخ و ساعت"
        : Fa(IdentityRules.NormalizeDigits(Value));

    private int _year = MinYear, _month = 1;
    private DateTime _today;
    private DateTime? _selected;
    private string _hour = "۰۰", _minute = "۰۰";
    private string? _error;
    private bool _open, _dateOnly;

    private bool CanStepBack => _year > MinYear || _month > 1;
    private bool CanStepForward => _year < MaxYear || _month < 12;
    private bool CanPickToday => _today != default && _calendar.GetYear(_today) is >= MinYear and <= MaxYear;
    private bool SelectionInView => _selected is { } date &&
        _calendar.GetYear(date) == _year && _calendar.GetMonth(date) == _month;
    private string MonthCaption => $"{Months[_month - 1]} {Fa(_year)}";

    private void Open()
    {
        if (Disabled || _open) return;

        var now = DateTimeOffset.UtcNow;
        _today = (UtcClock ? now.UtcDateTime : JalaliTime.InTehran(now)).Date;
        var hasDate = JalaliTime.TryParseLocal(Value, out var existing);
        _selected = hasDate ? existing.Date : null;
        _dateOnly = !RequireTime && hasDate && Value?.Contains(':') == false;
        var time = hasDate && !_dateOnly ? TimeOnly.FromDateTime(existing) : PreferredTime;
        _hour = Fa(TwoDigits(time.Hour));
        _minute = Fa(TwoDigits(time.Minute));
        ShowMonth(_selected ?? _today);
        SetPickerVisible(true);
    }

    private void SetPickerVisible(bool visible)
    {
        _open = visible;
        ClearPickerError();
    }

    private void Cancel() => SetPickerVisible(false);
    private void ClearPickerError() => _error = null;

    private void PreviousMonth() { if (CanStepBack) ShowMonth(_calendar.AddMonths(DateAt(1), -1)); }
    private void NextMonth() { if (CanStepForward) ShowMonth(_calendar.AddMonths(DateAt(1), 1)); }
    private void ChangeMonth(int month) { if (month is >= 1 and <= 12) { _month = month; ClearPickerError(); } }
    private void ChangeYear(int year) { if (year is >= MinYear and <= MaxYear) { _year = year; ClearPickerError(); } }

    private void ShowMonth(DateTime date)
    {
        _year = Math.Clamp(_calendar.GetYear(date), MinYear, MaxYear);
        _month = _calendar.GetMonth(date);
        ClearPickerError();
    }

    private void PickDay(DateTime date)
    {
        if (!_open || _calendar.GetYear(date) != _year || _calendar.GetMonth(date) != _month) return;
        _selected = date;
        ClearPickerError();
    }

    private void PickToday()
    {
        if (!CanPickToday) return;
        _selected = _today;
        ShowMonth(_today);
    }

    private Task Clear() => _open && AllowClear && !Disabled ? Apply(null) : Task.CompletedTask;

    private Task Commit()
    {
        if (!_open || Disabled || !SelectionInView || _selected is not { } date)
            return Task.CompletedTask;

        var value = FormatDay(date);
        var useClock = !DayOnly && (RequireTime || !_dateOnly);
        if (useClock)
        {
            if (!TryClockPart(_hour, 23, out var hour) || !TryClockPart(_minute, 59, out var minute))
            {
                _error = "ساعت باید بین ۰ و ۲۳، و دقیقه بین ۰ و ۵۹ باشد.";
                return Task.CompletedTask;
            }
            value += $" {TwoDigits(hour)}:{TwoDigits(minute)}";
        }

        // Leave date-only rules (such as 08:00 start or next-day midnight) to the existing caller.
        var valid = UtcClock || !useClock ? JalaliTime.TryParseLocal(value, out _) : JalaliTime.TryParse(value, out _);
        if (valid) return Apply(value);

        _error = "روز یا ساعت انتخاب‌شده معتبر نیست.";
        return Task.CompletedTask;
    }

    private Task Apply(string? value)
    {
        SetPickerVisible(false);
        return string.Equals(Value, value, StringComparison.Ordinal)
            ? Task.CompletedTask
            : ValueChanged.InvokeAsync(value);
    }

    private DateTime DateAt(int day) => _calendar.ToDateTime(_year, _month, day, 0, 0, 0, 0);
    private string FormatDay(DateTime date) => FormattableString.Invariant(
        $"{_calendar.GetYear(date):0000}/{_calendar.GetMonth(date):00}/{_calendar.GetDayOfMonth(date):00}");
    private string DayCaption(DateTime date, int day) => $"{Weekdays[SaturdayIndex(date)].Name}، {Fa(day)} {MonthCaption}";
    private static int SaturdayIndex(DateTime date) => ((int)date.DayOfWeek + 1) % 7;
    private static string TwoDigits(int value) => value.ToString("00", CultureInfo.InvariantCulture);
    private static bool TryClockPart(string text, int max, out int value) =>
        int.TryParse(IdentityRules.NormalizeDigits(text), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;
    private static string Fa(int n) => Fa(n.ToString(CultureInfo.InvariantCulture));
    private static string Fa(string text) => new(text.Select(c => c is >= '0' and <= '9' ? "۰۱۲۳۴۵۶۷۸۹"[c - '0'] : c).ToArray());
}
