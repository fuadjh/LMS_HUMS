namespace ReusableAccess.Contracts;

public sealed record TeacherAiScopeOption(string Id, string Title, string Kind, int Depth);
public sealed record TeacherAiPreparation(Guid Revision, Guid VersionId, int Version, string? ExistingIntroduction,
    TeacherAiScopeOption[] Sections);
public sealed record TeacherAiGenerate(Guid ExpectedRevision, Guid VersionId, string? SectionId, bool AcceptExternalTransfer);
public sealed record TeacherAiReference(int Number, string Id, string Title, string Kind, decimal? Hours);
public sealed record TeacherAiLesson(string Title, string Summary, int[] References);
public sealed record TeacherAiChapter(string Title, string Summary, int[] References, TeacherAiLesson[] Lessons);
public sealed record TeacherAiOutline(string Introduction, TeacherAiChapter[] Chapters);
public sealed record TeacherAiProposal(string Ticket, int Version, TeacherAiReference[] References, TeacherAiOutline Outline);
public sealed record TeacherAiApply(string Ticket, TeacherAiOutline Outline);
