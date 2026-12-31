using ReusableAccess.Contracts;
namespace ReusableAccess.Application.Academics;
public interface IExamBankManagement
{
    Task<ExamBankCourse[]> BankCourses(CancellationToken ct);
    Task<ExamBankEntries> BankEntries(Guid course, int page, bool retired, CancellationToken ct);
    Task<ExamBankEditData> BankEdit(Guid course, Guid id, CancellationToken ct);
    Task<bool> UpdateBankEntry(Guid course, Guid id, ExamBankUpdate input, CancellationToken ct);
    Task<int> RetireBankEntry(Guid course, Guid id, ExamBankRetire input, CancellationToken ct);
    Task<byte[]> ExportBank(Guid course, int part, CancellationToken ct);
    Task<ExamBankImportReport> ImportBank(Guid course, ExamBankWorkbookInput input, bool apply, CancellationToken ct);
}
