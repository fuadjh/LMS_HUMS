using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Only the V5 additions; keep the V4 model and previous migrations frozen.
internal static class AcademicUploadSchemaV5
{
    internal static void Build(ModelBuilder model)
    {
        model.Entity("ReusableAccess.Domain.Academics.AssignmentPromptFile", b =>
        {
            b.Property<Guid>("AssessmentId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("MediaId").HasColumnType("uniqueidentifier");
            b.HasKey("AssessmentId", "MediaId");
            b.HasIndex("MediaId").IsUnique();
            b.ToTable("AssignmentPromptFile", "lms");
            b.HasOne("ReusableAccess.Domain.Academics.Assessment").WithMany().HasForeignKey("AssessmentId").IsRequired().OnDelete(DeleteBehavior.NoAction);
            b.HasOne("ReusableAccess.Domain.Academics.Media").WithMany().HasForeignKey("MediaId").IsRequired().OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity("ReusableAccess.Domain.Academics.UploadPolicySetting", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uniqueidentifier");
            b.Property<Guid>("Revision").IsConcurrencyToken().HasColumnType("uniqueidentifier");
            b.Property<long>("ContentFileBytes").HasColumnType("bigint");
            b.Property<int>("PromptCount").HasColumnType("int");
            b.Property<long>("PromptFileBytes").HasColumnType("bigint");
            b.Property<long>("PromptTotalBytes").HasColumnType("bigint");
            b.Property<int>("SubmissionCount").HasColumnType("int");
            b.Property<long>("SubmissionFileBytes").HasColumnType("bigint");
            b.Property<long>("SubmissionTotalBytes").HasColumnType("bigint");
            b.HasKey("Id");
            b.ToTable("UploadPolicySetting", "lms");
        });
    }
}
