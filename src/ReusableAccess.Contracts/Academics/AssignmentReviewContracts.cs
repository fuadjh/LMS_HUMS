using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Contracts;

public sealed record AssignmentReviewRow(Guid Id, string Assignment, string Student, string StudentNumber, int Attempt,
    DateTimeOffset SentUtc, bool Late, EnrollmentStatus EnrollmentStatus, bool HasGrade, bool Published);

public sealed record AssignmentReviewDetail(Guid AssignmentId, string Assignment, string StudentNumber, EnrollmentStatus EnrollmentStatus,
    string Prompt, string Rubric, AttemptRow Attempt, decimal AssignmentLimit, decimal AttemptLimit, decimal ReviewLimit,
    bool CanGrade, bool CanRelease, bool HasOlderGrades);

public sealed record AssignmentReviewGradeInput(decimal? Score, string? Feedback, bool Publish, int? ExpectedRevision)
{
    public Guid? VoiceId { get; init; }
}
