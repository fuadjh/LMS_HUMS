using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal static class UploadModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<AssignmentPromptFile>(b =>
        {
            b.ToTable("AssignmentPromptFile", "lms");
            b.Property(x => x.AssessmentId).HasColumnType("uniqueidentifier");
            b.Property(x => x.MediaId).HasColumnType("uniqueidentifier");
            b.HasKey(x => new { x.AssessmentId, x.MediaId });
            b.HasIndex(x => x.MediaId).IsUnique();
            b.HasOne<Assessment>().WithMany().HasForeignKey(x => x.AssessmentId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Media>().WithMany().HasForeignKey(x => x.MediaId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<UploadPolicySetting>(b =>
        {
            b.ToTable("UploadPolicySetting", "lms");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever().HasColumnType("uniqueidentifier");
            b.Property(x => x.Revision).HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property(x => x.ContentFileBytes).HasColumnType("bigint");
            b.Property(x => x.PromptCount).HasColumnType("int");
            b.Property(x => x.PromptFileBytes).HasColumnType("bigint");
            b.Property(x => x.PromptTotalBytes).HasColumnType("bigint");
            b.Property(x => x.SubmissionCount).HasColumnType("int");
            b.Property(x => x.SubmissionFileBytes).HasColumnType("bigint");
            b.Property(x => x.SubmissionTotalBytes).HasColumnType("bigint");
        });
    }
}
