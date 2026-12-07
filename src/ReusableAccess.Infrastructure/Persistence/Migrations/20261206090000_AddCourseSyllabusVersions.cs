using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddCourseSyllabusVersions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "CourseSyllabusVersion", schema: "lms", columns: table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Number = table.Column<int>(type: "int", nullable: false),
            SourceUploadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            SchemaVersion = table.Column<int>(type: "int", nullable: false),
            DocumentJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
            CreatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            PublishedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
        }, constraints: table =>
        {
            table.PrimaryKey("PK_CourseSyllabusVersion", x => x.Id);
            table.ForeignKey(name: "FK_CourseSyllabusVersion_CatalogCourse_CourseId", column: x => x.CourseId,
                principalSchema: "lms", principalTable: "CatalogCourse", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_CourseSyllabusVersion_CourseId_Number", schema: "lms", table: "CourseSyllabusVersion", columns: new[] { "CourseId", "Number" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_CourseSyllabusVersion_CourseId_SourceUploadId", schema: "lms", table: "CourseSyllabusVersion", columns: new[] { "CourseId", "SourceUploadId" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_CourseSyllabusVersion_CourseId_PublishedUtc_Number", schema: "lms", table: "CourseSyllabusVersion", columns: new[] { "CourseId", "PublishedUtc", "Number" }, filter: "[PublishedUtc] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("Restore a verified backup rather than discarding published syllabus history.");
    }
}
