using System.Globalization;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Domain.Tests.Academics;

public sealed class TemplateSemesterTitleTests
{
    private static DateTimeOffset Tehran(int year, int month, int day) =>
        JalaliTime.FromDate(new PersianCalendar().ToDateTime(year, month, day, 0, 0, 0, 0));

    [Theory]
    [InlineData(1405, 9, 25, "مهرماه-۱۴۰۵")]
    [InlineData(1405, 7, 1, "مهرماه-۱۴۰۵")]
    [InlineData(1405, 10, 30, "مهرماه-۱۴۰۵")]
    [InlineData(1405, 11, 1, "بهمن‌ماه-۱۴۰۵")]
    [InlineData(1406, 1, 1, "بهمن‌ماه-۱۴۰۵")]
    [InlineData(1406, 3, 31, "بهمن‌ماه-۱۴۰۵")]
    [InlineData(1406, 4, 1, "تابستان-۱۴۰۶")]
    [InlineData(1406, 6, 31, "تابستان-۱۴۰۶")]
    public void StampUsesCurrentTehranSemesterAndItsStartingYear(int year, int month, int day, string expected)
    {
        var now = Tehran(year, month, day);
        Assert.Equal(expected, TemplateSemesterTitle.Label(now));
        Assert.True(TemplateSemesterTitle.TryStamp("  تمرین مستقل  ", now, out var title));
        Assert.Equal("تمرین مستقل · " + expected, title);
    }

    [Fact]
    public void MidnightMeansTehranNotUtc()
    {
        var transition = Tehran(1405, 7, 1);
        Assert.Equal("تابستان-۱۴۰۵", TemplateSemesterTitle.Label(transition.AddTicks(-1)));
        Assert.Equal("مهرماه-۱۴۰۵", TemplateSemesterTitle.Label(transition));
    }

    [Theory]
    [InlineData("تمرین · مقدماتی · مهر ۱۴۰۵", "تمرین · مقدماتی")]
    [InlineData("تمرین · تابستان-1406", "تمرین")]
    [InlineData("تمرین · مهر 1404 · بهمن‌ماه-١٤٠٥", "تمرین")]
    [InlineData("تمرین · بهمن", "تمرین · بهمن")]
    [InlineData("الگوی قدیمی", "الگوی قدیمی")]
    public void EditorAndAssignmentUseOnlyTheBaseName(string saved, string expected)
    {
        Assert.Equal(expected, TemplateSemesterTitle.BaseTitle(saved));
        Assert.True(TemplateSemesterTitle.TryStamp(saved, Tehran(1405, 9, 25), out var title));
        Assert.Equal(expected + " · مهرماه-۱۴۰۵", title);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("عنوان\nچند خطی")]
    public void InvalidBaseNamesAreRejected(string? input)
        => Assert.False(TemplateSemesterTitle.TryStamp(input, Tehran(1405, 9, 25), out _));

    [Fact]
    public void FinalTitleFitsStorageColumn()
    {
        var suffix = " · مهرماه-۱۴۰۵";
        var stem = new string('س', TemplateSemesterTitle.MaxLength - suffix.Length);
        var date = Tehran(1405, 9, 25);
        Assert.True(TemplateSemesterTitle.TryStamp(stem, date, out var title));
        Assert.Equal(TemplateSemesterTitle.MaxLength, title.Length);
        Assert.False(TemplateSemesterTitle.TryStamp(stem + "س", date, out _));
    }
}
