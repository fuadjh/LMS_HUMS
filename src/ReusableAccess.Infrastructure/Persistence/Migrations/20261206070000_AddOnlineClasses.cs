using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddOnlineClasses : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "OnlineClassSettings", schema: "lms", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false),
            Url = table.Column<string>(type: "nvarchar(360)", maxLength: 360, nullable: false),
            ProtectedSecret = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
            Capacity = table.Column<int>(type: "int", nullable: false),
            RetentionDays = table.Column<int>(type: "int", nullable: false),
        }, constraints: table =>
        {
            table.PrimaryKey("PK_OnlineClassSettings", x => x.Id);
        });
        migrationBuilder.CreateTable(name: "OnlineClass", schema: "lms", columns: table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            RequestedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            ClassName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
            TeacherName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
            ServerUrl = table.Column<string>(type: "nvarchar(360)", maxLength: 360, nullable: false),
            Reserved = table.Column<int>(type: "int", nullable: false),
            Present = table.Column<int>(type: "int", nullable: false),
            Attendees = table.Column<string>(type: "nvarchar(max)", nullable: false),
            TeacherPresent = table.Column<bool>(type: "bit", nullable: false),
            EndRequested = table.Column<bool>(type: "bit", nullable: false),
            RemoteSeen = table.Column<bool>(type: "bit", nullable: false),
            RecordingEnabled = table.Column<bool>(type: "bit", nullable: false),
            Cancelled = table.Column<bool>(type: "bit", nullable: false),
            RequestedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            StartedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            EndedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            ObservedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            NextRecordingCheckUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            RecordingUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
        }, constraints: table =>
        {
            table.PrimaryKey("PK_OnlineClass", x => x.Id);
            table.ForeignKey(name: "FK_OnlineClass_Offering_OfferingId", column: x => x.OfferingId, principalSchema: "lms", principalTable: "Offering", principalColumn: "Id");
            table.ForeignKey(name: "FK_OnlineClass_AspNetUsers_RequestedBy", column: x => x.RequestedBy, principalSchema: null, principalTable: "AspNetUsers", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_OnlineClass_OfferingId", table: "OnlineClass", schema: "lms", column: "OfferingId", unique: true, filter: "[EndedUtc] IS NULL");
        migrationBuilder.CreateIndex(name: "IX_OnlineClass_OfferingId_RequestedUtc", table: "OnlineClass", schema: "lms", columns: new[] { "OfferingId", "RequestedUtc" });
        migrationBuilder.CreateIndex(name: "IX_OnlineClass_RequestedBy", table: "OnlineClass", schema: "lms", column: "RequestedBy");
        migrationBuilder.CreateIndex(name: "IX_OnlineClass_EndedUtc_RequestedUtc", table: "OnlineClass", schema: "lms", columns: new[] { "EndedUtc", "RequestedUtc" });
        migrationBuilder.CreateIndex(name: "IX_OnlineClass_NextRecordingCheckUtc", table: "OnlineClass", schema: "lms", column: "NextRecordingCheckUtc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("Online session data must not be dropped automatically; restore a verified backup.");
    }
}
