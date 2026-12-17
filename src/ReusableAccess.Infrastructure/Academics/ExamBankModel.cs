using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal static class ExamBankModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<ExamBankQuestion>(b =>
        {
            b.ToTable("ExamBankQuestion", "lms", t => t.HasCheckConstraint("CK_ExamBankQuestion_Position", "[Position] > 0"));
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.HasKey(x => x.Id);
            b.Property(x => x.TeacherId).HasColumnType("uniqueidentifier");
            b.Property(x => x.CourseId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Revision).HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property(x => x.Position).HasColumnType("int");
            b.Property(x => x.ProtectedBody).HasColumnType("varbinary(max)").IsRequired();
            b.Property(x => x.ProtectedAnswer).HasColumnType("varbinary(max)").IsRequired();
            b.HasIndex(x => x.CourseId);
            // Not unique: swap the adjacent positions in one transaction without intermediate key collisions.
            b.HasIndex(x => new { x.TeacherId, x.CourseId, x.Position, x.Id });
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<CatalogCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<ExamStaffGrant>(b =>
        {
            b.ToTable("ExamStaffGrant", "lms", t => t.HasCheckConstraint("CK_ExamStaffGrant_Role", "[Role] IN (1, 2)"));
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.HasKey(x => x.Id);
            b.Property(x => x.UserId).HasColumnType("uniqueidentifier");
            b.Property(x => x.FacultyId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Role).HasColumnType("int");
            b.Property(x => x.Active).HasColumnType("bit");
            b.HasIndex(x => new { x.UserId, x.FacultyId, x.Role }).IsUnique();
            b.HasIndex(x => x.FacultyId);
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Faculty>().WithMany().HasForeignKey(x => x.FacultyId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
