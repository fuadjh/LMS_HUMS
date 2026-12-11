using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Contracts;

public sealed record AttachmentQuota(int MaxFiles, long MaxFileBytes, long MaxTotalBytes)
{
    public bool AllowsFile(long bytes) => bytes > 0 && bytes <= MaxFileBytes;
    public bool Fits(int count, long totalBytes) => count <= MaxFiles && totalBytes <= MaxTotalBytes;
}

// Values returned by the API are effective bytes, not unbounded infrastructure settings.
public sealed record LmsUploadPolicy(long ContentFileBytes, AttachmentQuota Prompt, AttachmentQuota Submission,
    long TransportBytes, Guid? Revision)
{
    public static LmsUploadPolicy Defaults { get; } = new(UploadLimits.CurriculumFileBytes,
        new(5, 25 * UploadLimits.MiB, 50 * UploadLimits.MiB),
        new(8, 25 * UploadLimits.MiB, 50 * UploadLimits.MiB), UploadLimits.FileBytes, null);

    public LmsUploadPolicy ConstrainTransport(long capacity)
    {
        var transport = Math.Min(TransportBytes, capacity);
        return this with
        {
            TransportBytes = transport,
            ContentFileBytes = Math.Min(ContentFileBytes, transport),
            Prompt = Prompt with { MaxFileBytes = Math.Min(Prompt.MaxFileBytes, transport) },
            Submission = Submission with { MaxFileBytes = Math.Min(Submission.MaxFileBytes, transport) }
        };
    }

    public long Limit(MediaPurpose purpose) => Math.Min(TransportBytes, purpose switch
    {
        MediaPurpose.CurriculumFile or MediaPurpose.LessonMaterial or MediaPurpose.TemplateMaterial => ContentFileBytes,
        MediaPurpose.AssignmentPrompt => Prompt.MaxFileBytes,
        MediaPurpose.Submission => Submission.MaxFileBytes,
        MediaPurpose.StudentAssignmentVoice or MediaPurpose.TeacherAssignmentVoice or MediaPurpose.DiscussionVoice => UploadLimits.VoiceBytes,
        MediaPurpose.CurriculumCover or MediaPurpose.OfferingTitleImage => UploadLimits.CurriculumCoverBytes,
        MediaPurpose.TemplateCover => UploadLimits.CoverBytes,
        MediaPurpose.RosterExcel or MediaPurpose.OfferingRosterExcel or MediaPurpose.CourseSyllabusExcel => UploadLimits.RosterBytes,
        _ => UploadLimits.FileBytes
    });
}

public sealed record LmsUploadPolicyEdit(long ContentFileBytes, AttachmentQuota? Prompt, AttachmentQuota? Submission,
    Guid? ExpectedRevision);
