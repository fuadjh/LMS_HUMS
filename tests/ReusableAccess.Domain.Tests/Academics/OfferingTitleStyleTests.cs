using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Domain.Tests.Academics;

public sealed class OfferingTitleStyleTests
{
    [Theory]
    [InlineData("#50367D", true)]
    [InlineData("#f1a238", true)]
    [InlineData("#fff", false)]
    [InlineData("#۱۲۳۴۵۶", false)]
    [InlineData("#123456;", false)]
    [InlineData(null, false)]
    public void OnlyRgbTripletsAreAllowed(string? value, bool expected)
        => Assert.Equal(expected, OfferingTitleStyle.IsColor(value));
}
