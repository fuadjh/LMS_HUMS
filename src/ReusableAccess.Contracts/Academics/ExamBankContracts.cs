namespace ReusableAccess.Contracts;

public enum ExamDifficulty { Easy = 1, Medium = 2, Hard = 3, VeryHard = 4 }
public enum ExamStaffRole { FacultyExamOffice = 1, ExamCenter = 2 }

//public sealed record ExamBankCourse(Guid Id, string Title, string Code);
public sealed record ExamBankRow(Guid Id, Guid Revision, int Position, string Stem, ExamDifficulty? Difficulty);
public sealed record ExamBankPage(int Page, int Total, ExamBankRow[] Items);
public sealed class ExamQuestionEdit
{
    public Guid? ExpectedRevision { get; set; }
    public string Stem { get; set; } = "";
    public string?[] Options { get; set; } = new string?[4];
    public int CorrectOption { get; set; }
    public ExamDifficulty? Difficulty { get; set; }
    public string? Title { get; set; }
    public int? Seconds { get; set; }
    public string? Source { get; set; }
    public string? Explanation { get; set; }
}
public sealed record ExamQuestionMove(Guid ExpectedRevision, int Direction);
public sealed class ExamWordInput
{
    public byte[] File { get; set; } = [];
    public string? PreviewHash { get; set; }
}
public sealed record ExamWordRow(int Table, int? Number, string Status, string? Note, string? Preview);
public sealed record ExamWordPreview(string Hash, ExamWordRow[] Rows, int Valid, int Placeholders, bool CanCommit);

public sealed record ExamStaffGrantEdit(Guid UserId, Guid FacultyId, ExamStaffRole Role, bool Active);
public sealed record ExamStaffGrantInfo(Guid Id, Guid UserId, string DisplayName, Guid FacultyId, string FacultyTitle, ExamStaffRole Role, bool Active);
public sealed record ExamStaffScope(Guid FacultyId, string FacultyTitle, ExamStaffRole Role);
