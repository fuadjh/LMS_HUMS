using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal static class CourseSyllabusModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<CourseSyllabusVersion>(b =>
        {
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property(x => x.CourseId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Number).HasColumnType("int");
            b.Property(x => x.SourceUploadId).HasColumnType("uniqueidentifier");
            b.Property(x => x.SchemaVersion).HasColumnType("int");
            b.Property(x => x.DocumentJson).HasColumnType("nvarchar(max)").IsRequired();
            b.Property(x => x.CreatedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.CreatedBy).HasColumnType("uniqueidentifier");
            b.Property(x => x.PublishedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.PublishedBy).HasColumnType("uniqueidentifier");
            b.HasKey(x => x.Id);
            b.HasOne<CatalogCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasIndex(x => new { x.CourseId, x.Number }).IsUnique();
            b.HasIndex(x => new { x.CourseId, x.SourceUploadId }).IsUnique();
            b.HasIndex(x => new { x.CourseId, x.PublishedUtc, x.Number }).HasFilter("[PublishedUtc] IS NOT NULL");
            b.ToTable("CourseSyllabusVersion", "lms");
        });
    }
}
