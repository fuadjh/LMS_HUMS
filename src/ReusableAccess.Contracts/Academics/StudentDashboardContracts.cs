namespace ReusableAccess.Contracts;

public sealed record UniversityBranding(string Title, byte[]? LogoPng);
public sealed record UniversityBrandingEdit(string Title, byte[]? LogoPng, bool RemoveLogo);
public sealed record StudentCourseCard(Guid Id, string Course, string Group, string Term, string? Color, int Completed, int Lessons)
{
    public int Materials { get; init; }
    public int Assignments { get; init; }
    public int Quizzes { get; init; }
    public int OnlineClasses { get; init; }
}
public sealed record StudentAgendaItem(Guid Id, Guid OfferingId, Guid? AssessmentId, string Kind, string Title, DateTimeOffset? DeadlineUtc);
public sealed record StudentDashboardData(UniversityBranding Branding, string DisplayName, string? StudyLabel, string[] Terms,
    int CoursesTotal, int AssignmentsTotal, int OfferedTotal, int? UnreadTotal, int Page, int PageSize,
    StudentCourseCard[] Courses, StudentAgendaItem[] Agenda);
public sealed record StudentDashboardReceipt(string Kind, Guid[] Ids);
