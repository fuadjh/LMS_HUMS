using ReusableAccess.Contracts;
namespace ReusableAccess.Application.Academics;
public interface IExamBankManagement
{
    Task<ExamBankManagedCourse[]> BankCourses(CancellationToken ct);
    Task<ExamBankAiCapabilities> BankAiCapabilities(Guid course, CancellationToken ct);
    Task<string> ExtractBankAiSource(Guid course, ExamDesignUpload input, CancellationToken ct);
    Task<ExamBankAiStyleSample[]> PreviewBankAiSamples(Guid course, ExamBankAiSampleRequest input, CancellationToken ct);
    Task<ExamBankAiDraft[]> GenerateBankAi(Guid course, ExamBankAiGenerate input, CancellationToken ct);
    Task<Guid> SaveBankAi(Guid course, ExamBankAiSave input, CancellationToken ct);
    Task<ExamBankEntries> BankEntries(Guid course, int page, bool retired, CancellationToken ct);
    Task<ExamBankBrowse> BrowseBank(Guid course, int page, bool retired, string? term, int? difficulty, bool? scenario,
        string? topic, bool includeTopics, CancellationToken ct);
    Task<int> BankExportParts(Guid course, CancellationToken ct);
    Task<Guid> CreateBankEntry(Guid course, ExamBankCreate input, CancellationToken ct);
    Task<ExamBankEditData> BankEdit(Guid course, Guid id, CancellationToken ct);
    Task<bool> UpdateBankEntry(Guid course, Guid id, ExamBankUpdate input, CancellationToken ct);
    Task<int> RetireBankEntry(Guid course, Guid id, ExamBankRetire input, CancellationToken ct);
    Task<byte[]> ExportBank(Guid course, int part, CancellationToken ct);
    Task<ExamBankImportReport> ImportBank(Guid course, ExamBankWorkbookInput input, bool apply, CancellationToken ct);
}
