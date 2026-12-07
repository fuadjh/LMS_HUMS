namespace ReusableAccess.Domain.Academics;

public sealed class OnlineClassSettings
{
    public int Id { get; set; }
    public string Url { get; set; } = "";
    public string ProtectedSecret { get; set; } = "";
    public int Capacity { get; set; }
    public int RetentionDays { get; set; }
}

public sealed class OnlineClass
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OfferingId { get; set; }
    public Guid RequestedBy { get; set; }
    public string ClassName { get; set; } = "";
    public string TeacherName { get; set; } = "";
    public string ServerUrl { get; set; } = "";
    public int Reserved { get; set; }
    public int Present { get; set; }
    public string Attendees { get; set; } = "";
    public bool TeacherPresent { get; set; }
    public bool EndRequested { get; set; }
    public bool RemoteSeen { get; set; }
    public bool RecordingEnabled { get; set; }
    public bool Cancelled { get; set; }
    public DateTimeOffset RequestedUtc { get; set; }
    public DateTimeOffset? StartedUtc { get; set; }
    public DateTimeOffset? EndedUtc { get; set; }
    public DateTimeOffset? ObservedUtc { get; set; }
    public DateTimeOffset? NextRecordingCheckUtc { get; set; }
    public string? RecordingUrl { get; set; }
}

public static class OnlineCapacity
{
    public static bool Fits(int ceiling, long external, long allocated, int requested) =>
        ceiling > 0 && external >= 0 && allocated >= 0 && requested > 0 &&
        external <= ceiling && allocated <= ceiling - external && requested <= ceiling - external - allocated;
}
