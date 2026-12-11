using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

internal static class AcademicStudyMediaSchemaV12
{
    internal static void Build(ModelBuilder model)
    {
        model.Entity("ReusableAccess.Domain.Academics.LearningMaterial", b =>
        {
            b.Property<string>("SubtitleFa").HasColumnType("nvarchar(max)");
            b.Property<string>("SubtitleEn").HasColumnType("nvarchar(max)");
            b.Property<Guid?>("InlineImageId").HasColumnType("uniqueidentifier");
            b.HasIndex("InlineImageId");
        });
        model.Entity("ReusableAccess.Domain.Academics.CourseDiscussionMessage", b =>
        {
            b.Property<Guid?>("PrivateStudentId").HasColumnType("uniqueidentifier");
            b.Property<Guid?>("VoiceId").HasColumnType("uniqueidentifier");
            b.Property<Guid?>("ReplyToId").HasColumnType("uniqueidentifier");
            b.Property<string>("ClipJson").HasColumnType("nvarchar(1500)").HasMaxLength(1500);
            b.HasIndex("VoiceId").IsUnique().HasFilter("[VoiceId] IS NOT NULL");
        });
        model.Entity("ReusableAccess.Domain.Academics.VideoReminder", b =>
        {

            b.ToTable("VideoReminder", "lms");
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.HasKey("Id");
            b.ToTable("VideoReminder", "lms");
            b.HasKey("Id");
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("OwnerId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("OfferingId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("LessonId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("MaterialKey").HasColumnType("uniqueidentifier");
            b.Property<Guid>("FileId").HasColumnType("uniqueidentifier");
            b.Property<int>("StartSecond").HasColumnType("int");
            b.Property<int>("EndSecond").HasColumnType("int");
            b.Property<string>("Note").HasColumnType("nvarchar(1000)").HasMaxLength(1000).IsRequired();
            b.Property<string>("Title").HasColumnType("nvarchar(180)").HasMaxLength(180).IsRequired();
            b.Property<DateTimeOffset>("CreatedUtc").HasColumnType("datetimeoffset");
            b.HasIndex("OwnerId", "OfferingId", "CreatedUtc");
        });
    }
}
