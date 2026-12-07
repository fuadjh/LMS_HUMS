namespace ReusableAccess.Contracts;

public sealed record SyllabusMetadata(string Code, string Title, string UnitType, string Prerequisites, string Concurrent,
    decimal TheoryCredits, decimal PracticeCredits, int TheoryHours, int PracticeHours, string Goal, string Description);
public sealed record SyllabusTopic(string Id, string? ParentId, int Order, string Kind, string Title, string Description, decimal? Hours);
public sealed record SyllabusListItem(string Kind, string Text);
public sealed record SyllabusDocument(int Schema, SyllabusMetadata Metadata, SyllabusTopic[] Topics,
    SyllabusListItem[] Methods, SyllabusListItem[] Assessments, SyllabusListItem[] References);
public sealed record SyllabusIssue(string Sheet, int Row, string Message);
public sealed record SyllabusPreview(SyllabusDocument? Document, SyllabusIssue[] Issues);
public sealed record SyllabusVersionInfo(Guid Id, int Number, DateTimeOffset CreatedUtc, DateTimeOffset? PublishedUtc);
public sealed record SyllabusView(SyllabusVersionInfo Version, SyllabusDocument Document);
public sealed record SyllabusManagement(string Title, string Code, bool CanImport, bool CanPublish,
    int? LatestPublished, SyllabusVersionInfo[] Versions);
public sealed record SyllabusWorkbookInput(Guid MediaId);
public sealed record SyllabusPublished(SyllabusView? Current);
