using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ReusableAccess.Contracts;

public static class LmsLogoutConfirmation
{
    public const string ClientId = "ReusableAccess.Web";
    public const string ParameterName = "ra_logout_token";
    private const int LifetimeSeconds = 120;

    public static string Create(string secret, string idToken, string callback, string state)
    {
        var expires = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + LifetimeSeconds)
            .ToString(CultureInfo.InvariantCulture);
        return expires + "." + Convert.ToHexString(Mac(secret, idToken, callback, state, expires));
    }

    public static bool IsValid(string? secret, string? proof, string? idToken,
        string callback, string? state)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrEmpty(idToken) ||
            string.IsNullOrEmpty(state) || proof is not { Length: >= 66 and <= 85 })
            return false;

        var separator = proof.IndexOf('.');
        if (separator < 1 || proof.Length - separator - 1 != 64)
            return false;

        var expires = proof[..separator];
        if (!long.TryParse(expires, NumberStyles.None, CultureInfo.InvariantCulture, out var until))
            return false;

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (until < now || until > now + LifetimeSeconds + 15)
            return false;

        try
        {
            var actual = Convert.FromHexString(proof[(separator + 1)..]);
            return CryptographicOperations.FixedTimeEquals(
                actual, Mac(secret, idToken, callback, state, expires));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Mac(string secret, string idToken, string callback, string state, string expires)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new[]
        {
            "LMS_HUMS/WebLogout/v1", ClientId, idToken, callback, state, expires
        });
        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
    }
}
