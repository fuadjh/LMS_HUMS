using System.Globalization;

namespace ReusableAccess.Contracts;

public static class UploadLimits
{
    public const long MiB = 1024 * 1024;
    public const long CurriculumFileBytes = 25 * MiB;
    public const long CurriculumCoverBytes = 3 * 1024 * 1024;
    public const long FileBytes = 250_000_000;
    public const long DefaultTransportBytes = 30_000_000;
    public const long CoverBytes = 3 * 1024 * 1024;
    public const int CoverMaxAxis = 4096;
    public const long RosterBytes = 8_000_000;
    public const int AttachmentMaxFiles = 8;
    public const long AttachmentMaxTotalBytes = AttachmentMaxFiles * FileBytes;
    public const int VoiceSampleRate = 16000;
    public const int VoiceSeconds = 60;
    public const long VoiceBytes = 44 + VoiceSeconds * VoiceSampleRate * 2L;
    public const string TransportKey = "Lms:UploadTransportMaxBytes";

    public static long TransportCap(string? value)
    {
        if (value is null) return DefaultTransportBytes;
        if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var bytes) && bytes is >= MiB and <= FileBytes)
            return bytes;
        throw new InvalidOperationException($"{TransportKey} must be an integer from {MiB} to {FileBytes} bytes.");
    }
}
