using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface ITeacherAi
{
    Task<TeacherAiPreparation> Prepare(Guid offering, CancellationToken ct);
    Task<TeacherAiProposal> Generate(Guid offering, TeacherAiGenerate input, CancellationToken ct);
    Task<LearningSaved> Apply(Guid offering, TeacherAiApply input, CancellationToken ct);
}
