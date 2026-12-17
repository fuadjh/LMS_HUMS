using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddExamBankFoundation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "ExamBankQuestion", schema: "lms", columns: t => new
        {
            Id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TeacherId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CourseId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Position = t.Column<int>(type: "int", nullable: false),
            Revision = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            ProtectedBody = t.Column<byte[]>(type: "varbinary(max)", nullable: false),
            ProtectedAnswer = t.Column<byte[]>(type: "varbinary(max)", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ExamBankQuestion", x => x.Id);
            t.CheckConstraint("CK_ExamBankQuestion_Position", "[Position] > 0");
            t.ForeignKey(name: "FK_ExamBankQuestion_AspNetUsers_TeacherId", column: x => x.TeacherId, principalTable: "AspNetUsers", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamBankQuestion_CatalogCourse_CourseId", column: x => x.CourseId, principalSchema: "lms", principalTable: "CatalogCourse", principalColumn: "Id");
        });
        migrationBuilder.CreateTable(name: "ExamStaffGrant", schema: "lms", columns: t => new
        {
            Id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            UserId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            FacultyId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Role = t.Column<int>(type: "int", nullable: false),
            Active = t.Column<bool>(type: "bit", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ExamStaffGrant", x => x.Id);
            t.CheckConstraint("CK_ExamStaffGrant_Role", "[Role] IN (1, 2)");
            t.ForeignKey(name: "FK_ExamStaffGrant_AspNetUsers_UserId", column: x => x.UserId, principalTable: "AspNetUsers", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamStaffGrant_Faculty_FacultyId", column: x => x.FacultyId, principalSchema: "lms", principalTable: "Faculty", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_ExamBankQuestion_CourseId", schema: "lms", table: "ExamBankQuestion", column: "CourseId");
        migrationBuilder.CreateIndex(name: "IX_ExamBankQuestion_TeacherId_CourseId_Position_Id", schema: "lms", table: "ExamBankQuestion", columns: ["TeacherId", "CourseId", "Position", "Id"]);
        migrationBuilder.CreateIndex(name: "IX_ExamStaffGrant_FacultyId", schema: "lms", table: "ExamStaffGrant", column: "FacultyId");
        migrationBuilder.CreateIndex(name: "IX_ExamStaffGrant_UserId_FacultyId_Role", schema: "lms", table: "ExamStaffGrant", columns: ["UserId", "FacultyId", "Role"], unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ExamStaffGrant", schema: "lms");
        migrationBuilder.DropTable(name: "ExamBankQuestion", schema: "lms");
    }
}
