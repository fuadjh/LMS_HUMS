namespace ReusableAccess.Contracts;

public enum ExamBankOrigin { Unknown = 0, Human = 1, Ai = 2, AiEdited = 3 }
public sealed record ExamBankBrowse(ExamBankEntry[] Rows, int Page, bool More, ExamDesignBankTopic[]? Topics);
public sealed record ExamBankQuestionDetails(ExamDesignBloom? Bloom, int? Seconds, decimal? Weight, decimal? Penalty,
    string? Source, string? Rationale);
public sealed record ExamBankCreate(string? Title, string Stem, string? Topic, ExamDesignLevel? Level, string?[] Options,
    int? Key, ExamBankQuestionDetails? Details);
public sealed record ExamBankManagedCourse(Guid Id, string Code, string Title, bool CanManage)
{
    public bool AiAvailable { get; init; }
}
public sealed record ExamBankEntry(Guid Id, Guid Revision, string? Title, string Stem, string? Topic, ExamDesignLevel? Level, DateTimeOffset? RetiredUtc)
{
    public ExamBankOrigin Origin { get; init; }
    public string? ScenarioTitle { get; init; }
}
public sealed record ExamBankEntries(ExamBankEntry[] Rows, int Page, bool More, int ExportParts);
public sealed record ExamBankEditData(Guid Revision, ExamDesignQuestion Question, bool LockedScenario);
public sealed record ExamBankUpdate(Guid Revision, string? Title, string Stem, string? Topic, ExamDesignLevel? Level, string?[] Options, int Key)
{
    public ExamBankQuestionDetails? Details { get; init; }
}
public sealed record ExamBankRetire(Guid Revision);
public sealed record ExamBankWorkbookInput(byte[] Bytes);
public sealed record ExamBankWorkbookRow(int Line, string Status, string? Detail = null);
public sealed record ExamBankImportReport(ExamBankWorkbookRow[] Rows, bool CanImport, int Imported);
