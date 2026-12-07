using Microsoft.EntityFrameworkCore;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal static class OnlineClassModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OnlineClassSettings>(b =>
        {
            b.Property(x => x.Id).HasColumnType("int").ValueGeneratedNever();
            b.Property(x => x.Url).HasColumnType("nvarchar(360)").HasMaxLength(360).IsRequired();
            b.Property(x => x.ProtectedSecret).HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();
            b.Property(x => x.Capacity).HasColumnType("int");
            b.Property(x => x.RetentionDays).HasColumnType("int");
            b.HasKey(x => x.Id);
            b.ToTable("OnlineClassSettings", "lms");
        });
        modelBuilder.Entity<OnlineClass>(b =>
        {
            b.Property(x => x.Id).HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property(x => x.OfferingId).HasColumnType("uniqueidentifier");
            b.Property(x => x.RequestedBy).HasColumnType("uniqueidentifier");
            b.Property(x => x.ClassName).HasColumnType("nvarchar(500)").HasMaxLength(500).IsRequired();
            b.Property(x => x.TeacherName).HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
            b.Property(x => x.ServerUrl).HasColumnType("nvarchar(360)").HasMaxLength(360).IsRequired();
            b.Property(x => x.Reserved).HasColumnType("int");
            b.Property(x => x.Present).HasColumnType("int");
            b.Property(x => x.Attendees).HasColumnType("nvarchar(max)").IsRequired();
            b.Property(x => x.TeacherPresent).HasColumnType("bit");
            b.Property(x => x.EndRequested).HasColumnType("bit");
            b.Property(x => x.RemoteSeen).HasColumnType("bit");
            b.Property(x => x.RecordingEnabled).HasColumnType("bit");
            b.Property(x => x.Cancelled).HasColumnType("bit");
            b.Property(x => x.RequestedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.StartedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.EndedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.ObservedUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.NextRecordingCheckUtc).HasColumnType("datetimeoffset");
            b.Property(x => x.RecordingUrl).HasColumnType("nvarchar(2000)").HasMaxLength(2000);
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.OfferingId).IsUnique().HasFilter("[EndedUtc] IS NULL");
            b.HasIndex(x => new { x.OfferingId, x.RequestedUtc });
            b.HasIndex(x => x.RequestedBy);
            b.HasIndex(x => new { x.EndedUtc, x.RequestedUtc });
            b.HasIndex(x => x.NextRecordingCheckUtc);
            b.HasOne<Offering>().WithMany().HasForeignKey(x => x.OfferingId).OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.ToTable("OnlineClass", "lms");
        });
    }
}
