namespace ReusableAccess.Domain.Academics;

public static class OfferingTitleStyle
{
    public const string DefaultColor = "#50367D";

    // A stored color can only be an RGB triplet, never user-supplied CSS.
    public static bool IsColor(string? value) => value is { Length: 7 } && value[0] == '#'
        && value.Skip(1).All(char.IsAsciiHexDigit);
}
