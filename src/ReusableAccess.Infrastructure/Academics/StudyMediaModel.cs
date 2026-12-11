using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal static class StudyMediaModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<LearningMaterial>(b =>
        {
            b.Property(x => x.SubtitleFa).HasColumnType("nvarchar(max)");
            b.Property(x => x.SubtitleEn).HasColumnType("nvarchar(max)");
            b.Property(x => x.InlineImageId).HasColumnType("uniqueidentifier");
            b.HasIndex(x => x.InlineImageId);
        });
        model.Entity<CourseDiscussionMessage>(b =>
        {
            b.Property(x => x.PrivateStudentId).HasColumnType("uniqueidentifier");
            b.Property(x => x.VoiceId).HasColumnType("uniqueidentifier");
            b.Property(x => x.ReplyToId).HasColumnType("uniqueidentifier");
            b.Property(x => x.ClipJson).HasColumnType("nvarchar(1500)").HasMaxLength(1500);
            b.HasIndex(x => x.VoiceId).IsUnique().HasFilter("[VoiceId] IS NOT NULL");
        });
        model.Entity<VideoReminder>(b =>
        {
            b.ToTable("VideoReminder", "lms");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property(x => x.OwnerId).HasColumnType("uniqueidentifier");
            b.Property(x => x.OfferingId).HasColumnType("uniqueidentifier");
            b.Property(x => x.LessonId).HasColumnType("uniqueidentifier");
            b.Property(x => x.MaterialKey).HasColumnType("uniqueidentifier");
            b.Property(x => x.FileId).HasColumnType("uniqueidentifier");
            b.Property(x => x.StartSecond).HasColumnType("int");
            b.Property(x => x.EndSecond).HasColumnType("int");
            b.Property(x => x.Note).HasColumnType("nvarchar(1000)").HasMaxLength(1000).IsRequired();
            b.Property(x => x.Title).HasColumnType("nvarchar(180)").HasMaxLength(180).IsRequired();
            b.Property(x => x.CreatedUtc).HasColumnType("datetimeoffset");
            b.HasIndex(x => new { x.OwnerId, x.OfferingId, x.CreatedUtc });
        });
    }
}
