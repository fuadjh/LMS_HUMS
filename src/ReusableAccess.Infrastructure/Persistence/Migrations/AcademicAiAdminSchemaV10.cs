using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Frozen V10 addition: historical migrations never depend on the live CLR settings type.
internal static class AcademicAiAdminSchemaV10
{
    internal static void Build(ModelBuilder model) => model.Entity("ReusableAccess.Domain.Academics.AiProviderSetting", b =>
    {
        b.Property<int>("Id").HasColumnType("int").ValueGeneratedNever();
        b.Property<bool>("Enabled").HasColumnType("bit");
        b.Property<string>("ProtectedApiKey").HasColumnType("nvarchar(4000)").HasMaxLength(4000).IsRequired();
        b.Property<string>("Model").HasColumnType("nvarchar(160)").HasMaxLength(160).IsRequired();
        b.Property<string>("SystemPrompt").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();
        b.Property<int>("MaxOutputTokens").HasColumnType("int");
        b.Property<string>("TokenLimitField").HasColumnType("nvarchar(32)").HasMaxLength(32).IsRequired();
        b.Property<int>("TimeoutSeconds").HasColumnType("int");
        b.Property<Guid>("Revision").HasColumnType("uniqueidentifier").IsConcurrencyToken();
        b.Property<DateTimeOffset>("UpdatedUtc").HasColumnType("datetimeoffset");
        b.HasKey("Id");
        b.ToTable("AiProviderSetting", "lms");
    });
}
