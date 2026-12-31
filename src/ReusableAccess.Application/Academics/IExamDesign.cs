using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IExamDesign
{
    Task<ExamDesignArchivePage> Archive(int page, string? search, CancellationToken ct);
    Task<ExamDesignDetail> ReviseQuestion(Guid offering, Guid exam, Guid question, ExamDesignReviseQuestion input, CancellationToken ct);
    Task<ExamDesignOfferingPage> OfferingExams(Guid offering, int page, CancellationToken ct);
    Task<ExamDesignContext> Context(Guid offering, CancellationToken ct);
    Task<ExamDesignHome> Home(Guid offering, CancellationToken ct);
    Task<ExamDesignBankPage> Bank(Guid offering, string? term, int? difficulty, bool? scenario, string? topic, Guid? origin, int page, CancellationToken ct, string? tab = null);
    Task<ExamDesignQuestion> BankItem(Guid offering, Guid item, CancellationToken ct);
    Task<ExamDesignQuestion[]> BankPick(Guid offering, Guid item, CancellationToken ct);
    Task<ExamDesignQuickResult> Quick(Guid offering, ExamDesignQuickInput input, CancellationToken ct);
    Task<ExamDesignImport> InspectWord(Guid offering, ExamDesignUpload input, CancellationToken ct);
    Task<string> ExtractSource(Guid offering, ExamDesignUpload input, CancellationToken ct);
    Task<ExamDesignQuestion[]> Suggest(Guid offering, ExamDesignAiInput input, CancellationToken ct);
    Task<ExamDesignSaved> Save(Guid offering, ExamDesignForm input, CancellationToken ct);
    Task<ExamDesignDetail> Get(Guid offering, Guid exam, CancellationToken ct);
    Task<ExamDesignDetail> Copy(Guid offering, Guid source, CancellationToken ct);
    Task<ExamDesignPrintable> Print(Guid offering, Guid exam, CancellationToken ct);
    Task<ExamDesignRow> Act(Guid offering, Guid exam, ExamDesignDecision input, CancellationToken ct);
    Task<ExamDesignStaffHome> StaffHome(CancellationToken ct);
    Task<ExamDesignGrantRow[]> Grants(Guid faculty, CancellationToken ct);
    Task<bool> Grant(ExamDesignAccessGrant input, CancellationToken ct);
    Task<ExamDesignStaffCase> Case(Guid exam, ExamDesignRole role, CancellationToken ct);
    Task<ExamDesignVisibleQuestion[]> CenterQuestions(Guid exam, CancellationToken ct);
    Task<ExamDesignKeyLine[]> Keys(Guid exam, ExamDesignRole role, CancellationToken ct);
    Task<ExamDesignRosterLine[]> Roster(Guid exam, ExamDesignRole role, CancellationToken ct);
    Task<ExamDesignStaffCase> AttachRoster(Guid exam, ExamDesignRosterSwap input, CancellationToken ct);
    Task<ExamDesignStaffCase> StaffAct(Guid exam, ExamDesignRole role, ExamDesignStaffAction input, CancellationToken ct);
    Task<byte[]> CenterWord(Guid exam, CancellationToken ct);
    Task<ExamDesignStudentRow[]> StudentHome(Guid offering, CancellationToken ct);
    Task<ExamDesignResult> Result(Guid offering, Guid exam, CancellationToken ct);
    Task<ExamDesignResult> Appeal(Guid offering, Guid exam, ExamDesignAppealInput input, CancellationToken ct);
    Task<ExamItemAnalysisReport> AnalyzeResults(Guid offering, Guid exam, CancellationToken ct);
    Task<ExamDesignReleaseStatus> ReleaseStatus(Guid offering, Guid exam, CancellationToken ct);
    Task<bool> SetResultMode(Guid offering, Guid exam, ExamDesignResultModeInput input, CancellationToken ct);
    Task<bool> PublishResults(Guid offering, Guid exam, CancellationToken ct);
    Task<bool> ReplyToAppeal(Guid offering, Guid exam, Guid student, ExamDesignAppealInput input, CancellationToken ct);
    Task<ExamDesignAttemptView> Attempt(Guid offering, Guid exam, bool start, ExamDesignAttemptChange? change, CancellationToken ct);
}
