using System.Xml;
using ReusableAccess.Contracts;
using Xunit;
using Assert = Xunit.Assert;

namespace ReusableAccess.Web.Tests;

public sealed class RichDocumentTests
{
    [Fact]
    public void KeepsPersianAndLtrParagraphsAndTables()
    {
        var document = RichDocument.Read(RichDocument.Prefix + "<doc><p dir=\"ltr\" style=\"text-align:right\"><strong>فارسی English</strong></p><figure class=\"table\"><table><tbody><tr><td>سلول</td></tr></tbody></table></figure></doc>",
            12000, false, out var image, out var content);
        Assert.True(content);
        Assert.False(image);
        Assert.Equal("ltr", (string?)document.Element("p")!.Attribute("dir"));
        Assert.Equal("سلول", document.Descendants("td").Single().Value);
    }

    [Theory]
    [InlineData("Vazirmatn")]
    [InlineData("Amiri")]
    [InlineData("Noto Sans Arabic")]
    [InlineData("Noto Naskh Arabic")]
    [InlineData("Noto Kufi Arabic")]
    public void RetainsApprovedFontFamilies(string family)
    {
        var value = RichDocument.Prefix + $"<doc><p><span style=\"font-family:{family}\">آزمون قلم</span></p></doc>";
        var document = RichDocument.Read(value, 12000, false, out _, out var content);
        Assert.True(content);
        Assert.Equal("font-family:" + family, (string?)document.Descendants("span").Single().Attribute("style"));
    }

    [Theory]
    [InlineData("<doc><script>bad</script></doc>")]
    [InlineData("<doc><img src=\"https://outside.invalid/a.png\"/></doc>")]
    [InlineData("<doc><a href=\"javascript:invalid\">x</a></doc>")]
    [InlineData("<doc><p onclick=\"invalid\">x</p></doc>")]
    [InlineData("<doc><p style=\"position:fixed\">x</p></doc>")]
    [InlineData("<doc><p style=\"font-family:unknown\">x</p></doc>")]
    [InlineData("<doc><img src=\"data:image/jpeg;base64,AAAA\"/></doc>")]
    public void RejectsUnapprovedElementsAndAssets(string xml) =>
        Assert.Throws<FormatException>(() => RichDocument.Read(RichDocument.Prefix + xml, 12000, false, out _, out _));

    [Fact]
    public void KeepsImageDisplayWidthOnBlockAndInlineImages()
    {
        var block = RichDocument.Read(RichDocument.Prefix + """
            <doc><figure class="image" style="width:43.75%"><img src="ra-legacy-image"/></figure></doc>
            """, 12000, true, out _, out _);
        Assert.Equal("width:43.75%", (string?)block.Element("figure")!.Attribute("style"));

        var inline = RichDocument.Read(RichDocument.Prefix + """
            <doc><p>نمونه <img src="ra-legacy-image" style="width:100%"/></p></doc>
            """, 12000, true, out _, out _);
        Assert.Equal("width:100%", (string?)inline.Descendants("img").Single().Attribute("style"));
    }

    [Theory]
    [InlineData("width:0%")]
    [InlineData("width:101%")]
    [InlineData("width:300px")]
    [InlineData("width:50%;position:fixed")]
    public void RejectsUnapprovedImageStyles(string style)
    {
        var value = RichDocument.Prefix + $"""
            <doc><figure class="image" style="{style}"><img src="ra-legacy-image"/></figure></doc>
            """;
        Assert.Throws<FormatException>(() => RichDocument.Read(value, 12000, true, out _, out _));
    }

    [Fact]
    public void LegacyImageMustComeFromAnAuthorizedContext()
    {
        var value = RichDocument.Prefix + "<doc><figure class=\"image\"><img src=\"ra-legacy-image\" alt=\"قدیمی\"/></figure></doc>";
        Assert.Throws<FormatException>(() => RichDocument.Read(value, 12000, false, out _, out _));
        _ = RichDocument.Read(value, 12000, true, out var legacy, out var content);
        Assert.True(legacy && content);
    }

    [Fact]
    public void RejectsDtdBeforeReadingTheDocument() => Assert.Throws<XmlException>(() =>
        RichDocument.Read(RichDocument.Prefix + "<!DOCTYPE doc [<!ENTITY a 'abc'>]><doc><p>&a;</p></doc>", 12000, false, out _, out _));
}
