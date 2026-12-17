namespace ReusableAccess.Contracts;

public enum ExamDesignMode { Bank = 1, Electronic = 2, Center = 3 }
public enum ExamDesignLevel { Easy = 1, Medium = 2, Hard = 3, VeryHard = 4 }
public enum ExamDesignTiming { CommonEnd = 1, FullFromStart = 2 }
public enum ExamDesignState { Draft = 1, Published = 2, Faculty = 3, Center = 4, Finalized = 5, Cancelled = 6 }
public enum ExamDesignHeld { Unrecorded = 0, Held = 1, NotHeld = 2 }
public enum ExamDesignRole { Office = 1, Center = 2 }

// Class (not record) for sensitive content: no generated ToString that dumps text or answers.
public sealed class ExamDesignQuestion
{
    public Guid Id { get; set; }
    public Guid? BankId { get; set; }
    public int? OriginalNumber { get; set; }
    public string Stem { get; set; } = "";
    public string?[] Options { get; set; } = new string?[4];
    public int? Key { get; set; }
    public ExamDesignLevel? Level { get; set; }
    public string? Topic { get; set; }
    public string? ScenarioTitle { get; set; }
    public string? Scenario { get; set; }
    public bool KeepScenarioTogether { get; set; }
    public Guid? BankCluster { get; set; }
    public int? ClusterSize { get; set; }
    public int? Seconds { get; set; }
    public string? Source { get; set; }
    public string? Rationale { get; set; }
    public string? TeacherEvidence { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Penalty { get; set; }
    public bool Ai { get; set; }
    public bool AiReviewed { get; set; }
}
public sealed class ExamDesignForm
{
    public Guid Id { get; set; }
    public Guid? ExpectedRevision { get; set; }
    public ExamDesignMode Mode { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateTimeOffset? StartsUtc { get; set; }
    public DateTimeOffset? LastStartUtc { get; set; }
    public DateTimeOffset? EndsUtc { get; set; }
    public int? Minutes { get; set; }
    public ExamDesignTiming Timing { get; set; } = ExamDesignTiming.CommonEnd;
    public bool CanGoBack { get; set; }
    public int? DefaultQuestionSeconds { get; set; }
    public decimal? ScoreScale { get; set; }
    public ExamDesignQuestion[] Items { get; set; } = [];
}
public sealed record ExamDesignRow(Guid Id, Guid OfferingId, string Course, string Group, string Term, string Title,
    DateTimeOffset CreatedUtc, DateTimeOffset? StartsUtc, ExamDesignMode Mode, ExamDesignState State, ExamDesignHeld Held, int Count);
public sealed record ExamDesignHome(bool Enabled, bool Ai, bool PdfText, string Course, string Group, string Term, ExamDesignRow[] Drafts, ExamDesignRow[] Library);
public sealed record ExamDesignTrail(DateTimeOffset AtUtc, string Action);
public sealed record ExamDesignDetail(ExamDesignRow Row, ExamDesignForm Form, bool QuestionApproved, bool RosterApproved,
    string? QuestionIssue, ExamDesignTrail[] Trail);
public sealed record ExamDesignBankRow(Guid Id, string Stem, ExamDesignLevel? Level, string? Topic, string? ScenarioTitle, Guid? OriginExamId);
public sealed record ExamDesignBankPage(ExamDesignBankRow[] Rows, int Page, bool More);
public sealed record ExamDesignCandidate(int Number, Guid? BankId, string Result, int? SimilarityPercent);
public sealed record ExamDesignSaved(Guid Id, Guid? Revision, int AddedToBank, ExamDesignCandidate[] BankReview);
public sealed record ExamDesignDecision(Guid ExpectedRevision, string Action);
public sealed record ExamDesignQuotas(int Easy, int Medium, int Hard, int VeryHard);
public sealed record ExamDesignQuickInput(int Total, ExamDesignQuotas Quotas, Guid[] ExcludeIds, string? Topic, bool IncludeScenarios);
public sealed record ExamDesignQuickResult(ExamDesignQuestion[] Items, ExamDesignQuotas Missing);
public sealed class ExamDesignUpload { public byte[] Bytes { get; set; } = []; public string Kind { get; set; } = "docx"; }
public sealed record ExamDesignImport(ExamDesignQuestion[] Items, int Skipped, string[] UnresolvedTitles);
public sealed class ExamDesignAiInput
{
    public string Excerpt { get; set; } = "";
    public int Total { get; set; }
    public ExamDesignQuotas Quotas { get; set; } = new(0,0,0,0);
    public bool AcceptExternalTransfer { get; set; }
}
public sealed record ExamDesignAccessGrant(Guid UserId, Guid FacultyId, ExamDesignRole Role, bool Active);
public sealed record ExamDesignGrantRow(Guid UserId, string Name, Guid FacultyId, string Faculty, ExamDesignRole Role, bool Active);
public sealed record ExamDesignStaffHome(bool Office, bool Center, ExamDesignRow[] Exams);
public sealed record ExamDesignStaffAction(Guid ExpectedRevision, string Action, DateTimeOffset? StartsUtc = null, string? Note = null);
public sealed record ExamDesignStaffCase(ExamDesignRow Exam, Guid Revision, bool QuestionApproved, bool RosterApproved, int RosterCount, string[] Actions, ExamDesignTrail[] Trail, string? RosterIssue);
public sealed record ExamDesignKeyLine(int Number, int Key);
public sealed record ExamDesignRosterSwap(Guid ExpectedRevision, byte[] Bytes);
public sealed record ExamDesignRosterLine(string FirstName, string LastName, string? NationalCode, string? StudentNumber, string? Room, string? Seat, string? Candidate);
public sealed record ExamDesignPrintable(string Title, string Course, string Group, DateTimeOffset? StartsUtc, int? Minutes, string? Description, ExamDesignVisibleQuestion[] Items);
// Explicit whitelist; never serialize a question-bank DTO to the candidate or to print.
public sealed record ExamDesignVisibleQuestion(int Number, string Stem, string?[] Options, string? ScenarioTitle, string? Scenario, string? Source);
public sealed record ExamDesignStudentRow(Guid Id, string Title, DateTimeOffset StartsUtc, DateTimeOffset LastStartUtc, bool Started, bool Done);
public sealed record ExamDesignAttemptView(Guid Revision, DateTimeOffset DeadlineUtc, DateTimeOffset? QuestionDeadlineUtc,
    bool Done, int Count, bool CanBack, int? Selected, ExamDesignVisibleQuestion? Item, int ScenarioOrdinal, int ScenarioCount);
public sealed record ExamDesignAttemptChange(Guid ExpectedRevision, int? Choice, string Action);
