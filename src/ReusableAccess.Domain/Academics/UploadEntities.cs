namespace ReusableAccess.Domain.Academics;

public sealed class AssignmentPromptFile
{
    public Guid AssessmentId { get; set; }
    public Guid MediaId { get; set; }
}

public sealed class UploadPolicySetting
{
    public Guid Id { get; set; }
    public Guid Revision { get; set; }
    public long ContentFileBytes { get; set; }
    public int PromptCount { get; set; }
    public long PromptFileBytes { get; set; }
    public long PromptTotalBytes { get; set; }
    public int SubmissionCount { get; set; }
    public long SubmissionFileBytes { get; set; }
    public long SubmissionTotalBytes { get; set; }
}
