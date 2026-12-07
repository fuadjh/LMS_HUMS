using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using ReusableAccess.Application.Errors;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class BigBlueButtonClient(IHttpClientFactory clients, IConfiguration config)
{
    internal const string DefaultUrl = "https://vc2.hums.ac.ir/bigbluebutton";
    internal bool ProtectedPlayback => bool.TryParse(config["Lms:Online:ProtectedPlayback"], out var enabled) && enabled;
    internal string Validate(string value)
    {
        string[] approved = [DefaultUrl, .. (config["Lms:Online:AllowedBaseUrls"] ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
        var clean = value.Trim().TrimEnd('/');
        if (clean.Length > 360 || !approved.Contains(clean, StringComparer.Ordinal) || !Uri.TryCreate(clean, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            !uri.AbsolutePath.EndsWith("/bigbluebutton", StringComparison.Ordinal))
            throw LmsError.Invalid("آدرس HTTPS در فهرست مجاز سرور LMS نیست.");
        return clean;
    }

    internal static string Encode(params (string Key, string Value)[] args) => string.Join("&", args.Select(p =>
        Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
    internal static string Checksum(string action, string query, string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(action + query + secret)));
    internal static string Token(string secret, string input) => Convert.ToHexStringLower(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(input)));
    internal string Url(string server, string secret, string action, params (string Key, string Value)[] args)
    {
        var q = Encode(args);
        return Validate(server) + "/api/" + action + "?" + (q.Length == 0 ? "" : q + "&") + "checksum=" + Checksum(action, q, secret);
    }
    internal bool PlaybackAllowed(string server, string? url) => ProtectedPlayback && Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 &&
        uri.GetLeftPart(UriPartial.Authority).Equals(new Uri(server).GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase) &&
        uri.AbsolutePath.StartsWith("/playback/", StringComparison.Ordinal);

    internal async Task<XElement> Call(string server, string secret, string action, CancellationToken ct,
        params (string Key, string Value)[] args)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var client = clients.CreateClient("LmsBbb");
            using var response = await client.GetAsync(Url(server, secret, action, args), HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var bounded = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(), timeout.Token)) != 0)
            {
                if (bounded.Length + read > 4_000_000) throw Unavailable();
                bounded.Write(buffer, 0, read);
            }
            bounded.Position = 0;
            using var xml = XmlReader.Create(bounded, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4_000_000 });
            var root = XDocument.Load(xml).Root;
            if (root?.Name.LocalName != "response") throw Unavailable();
            if (Text(root, "returncode").Equals("SUCCESS", StringComparison.OrdinalIgnoreCase)) return root;
            if (action == "getMeetings" && Text(root, "messageKey") == "noMeetings") return root;
            if (action == "getRecordings" && Text(root, "messageKey") == "noRecordings") return new XElement("response");
            if (action == "end" && Text(root, "messageKey") == "notFound") return new XElement("response");
            throw Unavailable();
        }
        catch (Exception e) when (e is HttpRequestException or IOException or XmlException || e is OperationCanceledException && !ct.IsCancellationRequested)
        { throw Unavailable(); }
    }
    internal static UseCaseException Unavailable() => new(503, "ارتباط با سرویس کلاس آنلاین تأیید نشد. دوباره تلاش کنید یا با پشتیبانی تماس بگیرید.");
    internal static string Text(XElement e, string name) => e.Element(name)?.Value ?? "";
    internal static int Number(XElement e, string name) => int.TryParse(Text(e, name), NumberStyles.None, CultureInfo.InvariantCulture, out var i) ? i : 0;
    internal static bool Yes(XElement e, string name) => bool.TryParse(Text(e, name), out var value) && value;
}
