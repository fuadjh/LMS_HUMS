using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Frozen, independent of the live CLR mappings.
internal static class AcademicExamDesignSchemaV13
{
    internal static void Build(ModelBuilder model)
    {
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignDraft", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("OfferingId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("CourseId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("OwnerId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("Revision").HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property<DateTimeOffset>("CreatedUtc").HasColumnType("datetimeoffset");
            b.Property<int>("Mode").HasColumnType("int");
            b.Property<int>("State").HasColumnType("int");
            b.Property<int>("Held").HasColumnType("int");
            b.Property<bool>("QuestionApproved").HasColumnType("bit");
            b.Property<bool>("RosterApproved").HasColumnType("bit");
            b.Property<bool>("Deferred").HasColumnType("bit");
            b.Property<int>("Count").HasColumnType("int");
            b.Property<int>("RosterCount").HasColumnType("int");
            b.Property<string>("Title").HasColumnType("nvarchar(180)").HasMaxLength(180).IsRequired();
            b.Property<DateTimeOffset?>("StartsUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("LastStartUtc").HasColumnType("datetimeoffset");
            b.Property<byte[]>("Body").HasColumnType("varbinary(max)").IsRequired();
            b.Property<byte[]>("Answer").HasColumnType("varbinary(max)").IsRequired();
            b.Property<byte[]>("Roster").HasColumnType("varbinary(max)");
            b.Property<byte[]>("Trail").HasColumnType("varbinary(max)");
            b.HasKey("Id");
            b.HasIndex("OfferingId", "OwnerId", "CreatedUtc");
            b.HasIndex("CourseId", "OwnerId", "CreatedUtc");
            b.HasIndex("OwnerId");
            b.HasIndex("OfferingId", "State", "StartsUtc");
            b.ToTable("ExamDesignDraft", "lms");
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignBankItem", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("OwnerId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("CourseId").HasColumnType("uniqueidentifier");
            b.Property<Guid?>("OriginExamId").HasColumnType("uniqueidentifier");
            b.Property<int?>("Level").HasColumnType("int");
            b.Property<DateTimeOffset>("CreatedUtc").HasColumnType("datetimeoffset");
            b.Property<byte[]>("Body").HasColumnType("varbinary(max)").IsRequired();
            b.Property<byte[]>("Answer").HasColumnType("varbinary(max)").IsRequired();
            b.HasKey("Id");
            b.HasIndex("CourseId", "OwnerId", "Level", "CreatedUtc");
            b.HasIndex("OwnerId");
            b.ToTable("ExamDesignBankItem", "lms");
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignGrant", b =>
        {
            b.Property<Guid>("UserId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("FacultyId").HasColumnType("uniqueidentifier");
            b.Property<int>("Role").HasColumnType("int");
            b.HasKey("UserId", "FacultyId", "Role");
            b.HasIndex("FacultyId");
            b.ToTable("ExamDesignGrant", "lms");
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignAttempt", b =>
        {
            b.Property<Guid>("ExamId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("StudentId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("Revision").HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property<DateTimeOffset>("DeadlineUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset>("ActiveSinceUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("SubmittedUtc").HasColumnType("datetimeoffset");
            b.Property<int>("Current").HasColumnType("int");
            b.Property<byte[]>("Response").HasColumnType("varbinary(max)").IsRequired();
            b.HasKey("ExamId", "StudentId");
            b.HasIndex("StudentId");
            b.ToTable("ExamDesignAttempt", "lms");
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignDraft", b =>
        {
            b.HasOne("ReusableAccess.Domain.Academics.Offering", null).WithMany().HasForeignKey("OfferingId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Domain.Academics.CatalogCourse", null).WithMany().HasForeignKey("CourseId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Infrastructure.Identity.ApplicationUser", null).WithMany().HasForeignKey("OwnerId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignBankItem", b =>
        {
            b.HasOne("ReusableAccess.Domain.Academics.CatalogCourse", null).WithMany().HasForeignKey("CourseId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Infrastructure.Identity.ApplicationUser", null).WithMany().HasForeignKey("OwnerId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignGrant", b =>
        {
            b.HasOne("ReusableAccess.Infrastructure.Identity.ApplicationUser", null).WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Domain.Academics.Faculty", null).WithMany().HasForeignKey("FacultyId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignAttempt", b =>
        {
            b.HasOne("ReusableAccess.Domain.Academics.ExamDesignDraft", null).WithMany().HasForeignKey("ExamId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Infrastructure.Identity.ApplicationUser", null).WithMany().HasForeignKey("StudentId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
    }
}
