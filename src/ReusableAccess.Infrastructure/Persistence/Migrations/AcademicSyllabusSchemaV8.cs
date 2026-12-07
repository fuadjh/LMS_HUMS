using System;
using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Frozen model for the historical migration and snapshot.
internal static class AcademicSyllabusSchemaV8
{
    internal static void Build(ModelBuilder model)
    {
        model.Entity("ReusableAccess.Domain.Academics.CourseSyllabusVersion", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("CourseId").HasColumnType("uniqueidentifier");
            b.Property<int>("Number").HasColumnType("int");
            b.Property<Guid>("SourceUploadId").HasColumnType("uniqueidentifier");
            b.Property<int>("SchemaVersion").HasColumnType("int");
            b.Property<string>("DocumentJson").HasColumnType("nvarchar(max)").IsRequired();
            b.Property<DateTimeOffset>("CreatedUtc").HasColumnType("datetimeoffset");
            b.Property<Guid>("CreatedBy").HasColumnType("uniqueidentifier");
            b.Property<DateTimeOffset?>("PublishedUtc").HasColumnType("datetimeoffset");
            b.Property<Guid?>("PublishedBy").HasColumnType("uniqueidentifier");
            b.HasKey("Id");
            b.HasOne("ReusableAccess.Domain.Academics.CatalogCourse").WithMany().HasForeignKey("CourseId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasIndex("CourseId", "Number").IsUnique();
            b.HasIndex("CourseId", "SourceUploadId").IsUnique();
            b.HasIndex("CourseId", "PublishedUtc", "Number").HasFilter("[PublishedUtc] IS NOT NULL");
            b.ToTable("CourseSyllabusVersion", "lms");
        });
    }
}
