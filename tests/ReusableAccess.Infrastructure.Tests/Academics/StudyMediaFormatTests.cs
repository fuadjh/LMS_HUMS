using ReusableAccess.Contracts;
using ReusableAccess.Infrastructure.Academics;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed class StudyMediaFormatTests
{
    [Fact]
    public void SrtAndVttHaveEquivalentTimingAndUnicode()
    {
        var a = StudySubtitles.Parse("\uFEFF1\r\n00:17:00,125 --> 00:17:02,500\r\n<i>توضیح فارسی</i>\r\n");
        var b = StudySubtitles.Parse("WEBVTT\n\nNOTE harmless\n\n17:00.125 --> 17:02.500 align:start\nتوضیح فارسی");
        Assert.Equal(new SubtitleCue(1020.125, 1022.5, "توضیح فارسی"), Assert.Single(a));
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("WEBVTT\n\n07:11.000 --> 07:10.000\noops")]
    [InlineData("WEBVTT\n\n99:00:00.000 --> 99:00:01.000\noutside")]
    [InlineData("not a subtitle")]
    public void RejectsMalformedSubtitles(string value) => Assert.Throws<FormatException>(() => StudySubtitles.Parse(value));

    [Fact]
    public void TextBlocksValidateFormattingAndDifferentiateFromLegacyText()
    {
        StudyTextBlock[] blocks = [new("text", "عنوان", "rtl", "right", "blue", 19), new("math", @"\frac{x}{2}"), new("image", "شرح تصویر")];
        Assert.True(StudyText.Valid(StudyText.Read(StudyText.Pack(blocks))));
        Assert.False(StudyText.Valid([new("html", "no")]));
        Assert.False(StudyText.Valid([new("text", "x", Align: "position:absolute")]));
        Assert.Equal("متن قدیمی", Assert.Single(StudyText.Read("متن قدیمی")).Text);
    }

    [Fact]
    public void BoundsRequireTwoOrderedTimestampsAndExactResourceIdentity()
    {
        var range = new VideoRange(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1020, 1200);
        Assert.True(VideoReminders.ValidRange(range));
        Assert.False(VideoReminders.ValidRange(range with { EndSecond = range.StartSecond }));
        Assert.False(VideoReminders.ValidRange(range with { EndSecond = 86401 }));
        Assert.False(VideoReminders.ValidRange(range with { FileId = Guid.Empty }));
    }
}
