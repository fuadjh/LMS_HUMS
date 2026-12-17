using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Frozen snapshot additions. The migration must not depend on the live CLR model configuration.
internal static class AcademicExamBankSchemaV13
{
    internal static void Build(ModelBuilder model)
    {
        const string q = "ReusableAccess.Domain.Academics.ExamBankQuestion";
        const string g = "ReusableAccess.Domain.Academics.ExamStaffGrant";
        const string user = "ReusableAccess.Infrastructure.Identity.ApplicationUser";
        model.Entity(q, b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("TeacherId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("CourseId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("Revision").HasColumnType("uniqueidentifier").IsConcurrencyToken();
            b.Property<int>("Position").HasColumnType("int");
            b.Property<byte[]>("ProtectedBody").HasColumnType("varbinary(max)").IsRequired();
            b.Property<byte[]>("ProtectedAnswer").HasColumnType("varbinary(max)").IsRequired();
            b.HasKey("Id");
            b.HasIndex("CourseId");
            b.HasIndex("TeacherId", "CourseId", "Position", "Id");
            b.ToTable("ExamBankQuestion", "lms", t => t.HasCheckConstraint("CK_ExamBankQuestion_Position", "[Position] > 0"));
        });
        model.Entity(g, b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("UserId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("FacultyId").HasColumnType("uniqueidentifier");
            b.Property<int>("Role").HasColumnType("int");
            b.Property<bool>("Active").HasColumnType("bit");
            b.HasKey("Id");
            b.HasIndex("FacultyId");
            b.HasIndex("UserId", "FacultyId", "Role").IsUnique();
            b.ToTable("ExamStaffGrant", "lms", t => t.HasCheckConstraint("CK_ExamStaffGrant_Role", "[Role] IN (1, 2)"));
        });
        model.Entity(q, b =>
        {
            b.HasOne(user, null).WithMany().HasForeignKey("TeacherId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Domain.Academics.CatalogCourse", null).WithMany().HasForeignKey("CourseId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
        model.Entity(g, b =>
        {
            b.HasOne(user, null).WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Domain.Academics.Faculty", null).WithMany().HasForeignKey("FacultyId").OnDelete(DeleteBehavior.NoAction).IsRequired();
        });
    }
}
