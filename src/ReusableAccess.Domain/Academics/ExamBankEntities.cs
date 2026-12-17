namespace ReusableAccess.Domain.Academics;

public sealed class ExamBankQuestion
{
    public Guid Id { get; set; }
    public Guid TeacherId { get; set; }
    public Guid CourseId { get; set; }
    public int Position { get; set; }
    public Guid Revision { get; set; }
    public byte[] ProtectedBody { get; set; } = [];
    public byte[] ProtectedAnswer { get; set; } = [];
}

// This is an exam-only grant; it is not an LMS education admin grant or a legacy access role.
public sealed class ExamStaffGrant
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid FacultyId { get; set; }
    public int Role { get; set; }
    public bool Active { get; set; }
}
