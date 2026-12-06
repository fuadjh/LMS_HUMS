using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Frozen additions to the V5 snapshot. Do not use the runtime academic model in historical migrations.
internal static class AcademicOfferingStyleSchemaV6
{
    internal static void Build(ModelBuilder model)
    {
        model.Entity("ReusableAccess.Domain.Academics.TemplateVersion", b =>
        {
            b.Metadata.RemoveIndex(new[] { b.Metadata.FindProperty("TemplateId")!, b.Metadata.FindProperty("Number")! });
            b.Property<int>("Edition").HasColumnType("int").HasDefaultValue(1);
            b.Property<string>("DisplayTitle").HasColumnType("nvarchar(180)").HasMaxLength(180);
            b.HasIndex("TemplateId", "Number", "Edition").IsUnique();
        });
        model.Entity("ReusableAccess.Domain.Academics.Offering", b =>
        {
            b.Property<string>("TitleCardColor").HasColumnType("nvarchar(7)").HasMaxLength(7);
            b.Property<Guid?>("TitleCardImageId").HasColumnType("uniqueidentifier");
            b.Property<Guid?>("RestoredTemplateVersionId").HasColumnType("uniqueidentifier");
            b.HasIndex("TitleCardImageId");
            b.HasIndex("RestoredTemplateVersionId");
            b.HasOne("ReusableAccess.Domain.Academics.Media").WithMany().HasForeignKey("TitleCardImageId").OnDelete(DeleteBehavior.NoAction);
            b.HasOne("ReusableAccess.Domain.Academics.TemplateVersion").WithMany().HasForeignKey("RestoredTemplateVersionId").OnDelete(DeleteBehavior.NoAction);
        });
    }
}
