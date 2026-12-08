using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddStudentDashboard : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "UniversityDashboardSettings", schema: "lms", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false),
            Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
            LogoPng = table.Column<byte[]>(type: "varbinary(max)", nullable: true)
        }, constraints: table => { table.PrimaryKey("PK_UniversityDashboardSettings", x => x.Id); });
        migrationBuilder.CreateTable(name: "StudentDashboardSeen", schema: "lms", columns: table => new
        {
            UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
            ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
        }, constraints: table => { table.PrimaryKey("PK_StudentDashboardSeen", x => new { x.UserId, x.Kind, x.ItemId }); });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StudentDashboardSeen", schema: "lms");
        migrationBuilder.DropTable(name: "UniversityDashboardSettings", schema: "lms");
    }
}
