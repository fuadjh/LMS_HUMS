using System;
using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

// Frozen V7 relational model; keep historical target models independent of runtime entities.
internal static class AcademicOnlineSchemaV7
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("ReusableAccess.Domain.Academics.OnlineClassSettings", b =>
        {
            b.Property<int>("Id").HasColumnType("int").ValueGeneratedNever();
            b.Property<string>("Url").HasColumnType("nvarchar(360)").HasMaxLength(360).IsRequired();
            b.Property<string>("ProtectedSecret").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();
            b.Property<int>("Capacity").HasColumnType("int");
            b.Property<int>("RetentionDays").HasColumnType("int");
            b.HasKey("Id");
            b.ToTable("OnlineClassSettings", "lms");
        });
        modelBuilder.Entity("ReusableAccess.Domain.Academics.OnlineClass", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            b.Property<Guid>("OfferingId").HasColumnType("uniqueidentifier");
            b.Property<Guid>("RequestedBy").HasColumnType("uniqueidentifier");
            b.Property<string>("ClassName").HasColumnType("nvarchar(500)").HasMaxLength(500).IsRequired();
            b.Property<string>("TeacherName").HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
            b.Property<string>("ServerUrl").HasColumnType("nvarchar(360)").HasMaxLength(360).IsRequired();
            b.Property<int>("Reserved").HasColumnType("int");
            b.Property<int>("Present").HasColumnType("int");
            b.Property<string>("Attendees").HasColumnType("nvarchar(max)").IsRequired();
            b.Property<bool>("TeacherPresent").HasColumnType("bit");
            b.Property<bool>("EndRequested").HasColumnType("bit");
            b.Property<bool>("RemoteSeen").HasColumnType("bit");
            b.Property<bool>("RecordingEnabled").HasColumnType("bit");
            b.Property<bool>("Cancelled").HasColumnType("bit");
            b.Property<DateTimeOffset>("RequestedUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("StartedUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("EndedUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("ObservedUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("NextRecordingCheckUtc").HasColumnType("datetimeoffset");
            b.Property<string>("RecordingUrl").HasColumnType("nvarchar(2000)").HasMaxLength(2000);
            b.HasKey("Id");
            b.HasIndex("OfferingId").IsUnique().HasFilter("[EndedUtc] IS NULL");
            b.HasIndex("OfferingId", "RequestedUtc");
            b.HasIndex("RequestedBy");
            b.HasIndex("EndedUtc", "RequestedUtc");
            b.HasIndex("NextRecordingCheckUtc");
            b.HasOne("ReusableAccess.Domain.Academics.Offering").WithMany().HasForeignKey("OfferingId").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.HasOne("ReusableAccess.Infrastructure.Identity.ApplicationUser").WithMany().HasForeignKey("RequestedBy").OnDelete(DeleteBehavior.NoAction).IsRequired();
            b.ToTable("OnlineClass", "lms");
        });
    }
}
