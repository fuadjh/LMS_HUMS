using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IExamAnswerSheetSettings
{
    Task<bool> SetAnswerSheetPolicy(Guid offering, Guid exam, ExamAnswerSheetPolicyInput input, CancellationToken ct);
    Task<bool> ExtendAnswerSheet(Guid offering, Guid exam, ExamAnswerSheetExtensionInput input, CancellationToken ct);
}
