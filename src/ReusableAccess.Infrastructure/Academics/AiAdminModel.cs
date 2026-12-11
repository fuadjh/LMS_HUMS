using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal static class AiAdminModel
{
    internal static void Configure(ModelBuilder model) => model.Entity<AiProviderSetting>(b =>
    {
        b.Property(x => x.Id).HasColumnType("int").ValueGeneratedNever();
        b.Property(x => x.Enabled).HasColumnType("bit");
        b.Property(x => x.TeacherSuggestionsEnabled).HasColumnType("bit");
        b.Property(x => x.ProtectedApiKey).HasColumnType("nvarchar(4000)").HasMaxLength(4000).IsRequired();
        b.Property(x => x.Model).HasColumnType("nvarchar(160)").HasMaxLength(160).IsRequired();
        b.Property(x => x.SystemPrompt).HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();
        b.Property(x => x.MaxOutputTokens).HasColumnType("int");
        b.Property(x => x.TokenLimitField).HasColumnType("nvarchar(32)").HasMaxLength(32).IsRequired();
        b.Property(x => x.TimeoutSeconds).HasColumnType("int");
        b.Property(x => x.Revision).HasColumnType("uniqueidentifier").IsConcurrencyToken();
        b.Property(x => x.UpdatedUtc).HasColumnType("datetimeoffset");
        b.HasKey(x => x.Id);
        b.ToTable("AiProviderSetting", "lms");
    });
}
