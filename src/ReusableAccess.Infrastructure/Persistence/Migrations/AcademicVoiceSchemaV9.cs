using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

internal static class AcademicVoiceSchemaV9
{
    internal static void Build(ModelBuilder model) => model.Entity("ReusableAccess.Domain.Academics.AssessmentGrade", b =>
    {
        b.Property<Guid?>("VoiceId").HasColumnType("uniqueidentifier");
        b.HasIndex("VoiceId");
        b.HasOne("ReusableAccess.Domain.Academics.Media", null).WithMany().HasForeignKey("VoiceId").OnDelete(DeleteBehavior.NoAction);
    });
}
