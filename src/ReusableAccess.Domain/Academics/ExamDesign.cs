namespace ReusableAccess.Domain.Academics;

// New additive tables; deliberately not aliases of the historically distributed ExamBankFoundation tables.
public sealed class ExamDesignDraft
{
    public Guid Id { get; set; }
    public Guid OfferingId { get; set; }
    public Guid CourseId { get; set; }
    public Guid OwnerId { get; set; }
    public Guid Revision { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
    public int Mode { get; set; }
    public int State { get; set; }
    public int Held { get; set; }
    public bool QuestionApproved { get; set; }
    public bool RosterApproved { get; set; }
    public bool Deferred { get; set; }
    public int Count { get; set; }
    public int RosterCount { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset? StartsUtc { get; set; }
    public DateTimeOffset? LastStartUtc { get; set; }
    public DateTimeOffset? ResultsCloseUtc { get; set; }
    public DateTimeOffset? ResultsPublishedUtc { get; set; }
    public bool AutoPublishResults { get; set; }
    public byte[] Body { get; set; } = [];
    public byte[] Answer { get; set; } = [];
    public byte[]? Roster { get; set; }
    public byte[]? Trail { get; set; }
}
public sealed class ExamDesignBankItem
{
    public DateTimeOffset? RetiredUtc { get; set; }
    public Guid? ManagementRevision { get; set; }
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public Guid CourseId { get; set; }
    public Guid? OriginExamId { get; set; }
    public int? Level { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
    public byte[] Body { get; set; } = [];
    public byte[] Answer { get; set; } = [];
}
public sealed class ExamDesignGrant
{
    public Guid UserId { get; set; }
    public Guid FacultyId { get; set; }
    public int Role { get; set; }
}
public sealed class ExamDesignAttempt
{
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public Guid Revision { get; set; }
    public DateTimeOffset DeadlineUtc { get; set; }
    public DateTimeOffset ActiveSinceUtc { get; set; }
    public DateTimeOffset? SubmittedUtc { get; set; }
    public int Current { get; set; }
    public decimal? ResultScore { get; set; }
    public string? AppealText { get; set; }
    public DateTimeOffset? AppealedUtc { get; set; }
    public string? AppealReply { get; set; }
    public DateTimeOffset? AppealAnsweredUtc { get; set; }
    public byte[] Response { get; set; } = [];
}
