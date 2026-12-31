using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal static class ExamDesignModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<ExamDesignDraft>(b =>
        {
            b.Property(x => x.ResultsCloseUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.ResultsPublishedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.AutoPublishResults).HasColumnType("bit");
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property(x => x.OfferingId).HasColumnType("uniqueidentifier");
            b.Property(x => x.CourseId).HasColumnType("uniqueidentifier");
            b.Property(x => x.OwnerId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Revision).HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property(x => x.CreatedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.Mode).HasColumnType("int");
            b.Property(x => x.State).HasColumnType("int");
            b.Property(x => x.Held).HasColumnType("int");
            b.Property(x => x.QuestionApproved).HasColumnType("bit");
            b.Property(x => x.RosterApproved).HasColumnType("bit");
            b.Property(x => x.Deferred).HasColumnType("bit");
            b.Property(x => x.Count).HasColumnType("int");
            b.Property(x => x.RosterCount).HasColumnType("int");
            b.Property(x => x.Title).HasColumnType("nvarchar(180)").HasMaxLength(180).IsRequired();
            b.Property(x => x.StartsUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.LastStartUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.Body).HasColumnType("varbinary(max)").IsRequired();
            b.Property(x => x.Answer).HasColumnType("varbinary(max)").IsRequired();
            b.Property(x => x.Roster).HasColumnType("varbinary(max)");
            b.Property(x => x.Trail).HasColumnType("varbinary(max)");
            b.HasKey("Id");
            b.HasIndex("OfferingId", "OwnerId", "CreatedUtc");
            b.HasIndex("CourseId", "OwnerId", "CreatedUtc");
            b.HasIndex("OwnerId");
            b.HasIndex("OfferingId", "State", "StartsUtc");
            b.ToTable("ExamDesignDraft", "lms");
        });
        model.Entity<ExamDesignBankItem>(b =>
        {
            b.Property(x => x.RetiredUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.ManagementRevision).HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property(x => x.OwnerId).HasColumnType("uniqueidentifier");
            b.Property(x => x.CourseId).HasColumnType("uniqueidentifier");
            b.Property(x => x.OriginExamId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Level).HasColumnType("int");
            b.Property(x => x.CreatedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.Body).HasColumnType("varbinary(max)").IsRequired();
            b.Property(x => x.Answer).HasColumnType("varbinary(max)").IsRequired();
            b.HasKey("Id");
            b.HasIndex("CourseId", "OwnerId", "Level", "CreatedUtc");
            b.HasIndex("OwnerId");
            b.ToTable("ExamDesignBankItem", "lms");
        });
        model.Entity<ExamDesignGrant>(b =>
        {
            b.Property(x => x.UserId).HasColumnType("uniqueidentifier");
            b.Property(x => x.FacultyId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Role).HasColumnType("int");
            b.HasKey("UserId", "FacultyId", "Role");
            b.HasIndex("FacultyId");
            b.ToTable("ExamDesignGrant", "lms");
        });
        model.Entity<ExamDesignAttempt>(b =>
        {
            b.Property(x => x.ResultScore).HasColumnType("decimal(9,2)").HasPrecision(9,2);
            b.Property(x => x.AppealText).HasColumnType("nvarchar(1500)").HasMaxLength(1500);
            b.Property(x => x.AppealedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.AppealReply).HasColumnType("nvarchar(1500)").HasMaxLength(1500);
            b.Property(x => x.AppealAnsweredUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.ExamId).HasColumnType("uniqueidentifier");
            b.Property(x => x.StudentId).HasColumnType("uniqueidentifier");
            b.Property(x => x.Revision).HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property(x => x.DeadlineUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.ActiveSinceUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.SubmittedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.Current).HasColumnType("int");
            b.Property(x => x.Response).HasColumnType("varbinary(max)").IsRequired();
            b.HasKey("ExamId", "StudentId");
            b.HasIndex("StudentId");
            b.ToTable("ExamDesignAttempt", "lms");
        });
        model.Entity<ExamDesignDraft>(b =>
        {
            b.HasOne<Offering>().WithMany().HasForeignKey("OfferingId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne<CatalogCourse>().WithMany().HasForeignKey("CourseId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey("OwnerId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity<ExamDesignBankItem>(b =>
        {
            b.HasOne<CatalogCourse>().WithMany().HasForeignKey("CourseId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey("OwnerId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity<ExamDesignGrant>(b =>
        {
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne<Faculty>().WithMany().HasForeignKey("FacultyId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity<ExamDesignAttempt>(b =>
        {
            b.HasOne<ExamDesignDraft>().WithMany().HasForeignKey("ExamId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey("StudentId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
    }
}
