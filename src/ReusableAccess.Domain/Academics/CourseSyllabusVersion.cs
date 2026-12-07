namespace ReusableAccess.Domain.Academics;

// Catalog-level publication, unrelated to Offering.CurriculumVersion (teacher content).
public sealed class CourseSyllabusVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public int Number { get; set; }
    public Guid SourceUploadId { get; set; } // provenance, not an FK to the temporary media
    public int SchemaVersion { get; set; }
    public string DocumentJson { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset? PublishedUtc { get; set; }
    public Guid? PublishedBy { get; set; }
}
