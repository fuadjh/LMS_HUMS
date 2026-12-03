using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Domain.Tests.Academics;

public sealed class TemplateSemesterTitleTests
{
    [Theory]
    [InlineData("تمرین · مهر 1405", "تمرین · مهر ۱۴۰۵")]
    [InlineData("پرستاری · عمل · بهمن ١٤٠٦", "پرستاری · عمل · بهمن ۱۴۰۶")]
    [InlineData(" تمرین ·   تابستان ۱۴۰۴ ", "تمرین · تابستان ۱۴۰۴")]
    [InlineData("تمرین·مهر 1300", "تمرین · مهر ۱۳۰۰")]
    [InlineData("تمرین · بهمن 1600", "تمرین · بهمن ۱۶۰۰")]
    public void ValidSemesterKeepsTitleAndNormalizesSuffix(string input, string expected)
    {
        Assert.True(TemplateSemesterTitle.TryNormalize(input, out var display));
        Assert.Equal(expected, display);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("عنوان بدون نیم‌سال")]
    [InlineData(" · مهر ۱۴۰۵")]
    [InlineData("عنوان · پاییز ۱۴۰۵")]
    [InlineData("عنوان · مهر ۱۲۹۹")]
    [InlineData("عنوان · مهر ۱۶۰۱")]
    [InlineData("عنوان · مهر ۱۴۰۵ توضیح اضافی")]
    [InlineData("عنوان\nچند خطی · مهر ۱۴۰۵")]
    public void InvalidTemplateTitleIsRejected(string? input)
        => Assert.False(TemplateSemesterTitle.TryNormalize(input, out _));

    [Fact]
    public void CanonicalTitleMustFitTheExistingColumn()
    {
        var suffix = " · مهر ۱۴۰۵";
        var stem = new string('س', TemplateSemesterTitle.MaxLength - suffix.Length);
        Assert.True(TemplateSemesterTitle.TryNormalize(stem + suffix, out var title));
        Assert.Equal(TemplateSemesterTitle.MaxLength, title.Length);
        Assert.False(TemplateSemesterTitle.TryNormalize(stem + "س·مهر ۱۴۰۵", out _));
    }

    [Fact]
    public void AssignmentTitleDropsTheBankSuffixButKeepsLegacyNames()
    {
        Assert.Equal("تمرین · مقدماتی", TemplateSemesterTitle.BaseTitle("تمرین · مقدماتی · مهر ۱۴۰۵"));
        Assert.Equal("الگوی قدیمی", TemplateSemesterTitle.BaseTitle("الگوی قدیمی"));
        Assert.Equal("تمرین · بهمن", TemplateSemesterTitle.BaseTitle("تمرین · بهمن"));
    }
}
