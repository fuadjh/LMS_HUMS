using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddLmsExamDesigner : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // master18.4 does not carry the separately distributed ExamBankFoundation migration.
        // Do not silently provision a parallel, empty bank on an installation already using it.
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'lms.ExamBankQuestion', N'U') IS NOT NULL
               OR OBJECT_ID(N'lms.ExamStaffGrant', N'U') IS NOT NULL
            BEGIN
                ;THROW 51048, 'Legacy ExamBankFoundation detected. Verify and plan migration of existing exam data before this upgrade.', 1;
            END;
            """);
        migrationBuilder.CreateTable(name: "ExamDesignDraft", schema: "lms", columns: t => new
        {
            Id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OfferingId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CourseId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OwnerId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Revision = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CreatedUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            Mode = t.Column<int>(type: "int", nullable: false),
            State = t.Column<int>(type: "int", nullable: false),
            Held = t.Column<int>(type: "int", nullable: false),
            QuestionApproved = t.Column<bool>(type: "bit", nullable: false),
            RosterApproved = t.Column<bool>(type: "bit", nullable: false),
            Deferred = t.Column<bool>(type: "bit", nullable: false),
            Count = t.Column<int>(type: "int", nullable: false),
            RosterCount = t.Column<int>(type: "int", nullable: false),
            Title = t.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
            StartsUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            LastStartUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            Body = t.Column<byte[]>(type: "varbinary(max)", nullable: false),
            Answer = t.Column<byte[]>(type: "varbinary(max)", nullable: false),
            Roster = t.Column<byte[]>(type: "varbinary(max)", nullable: true),
            Trail = t.Column<byte[]>(type: "varbinary(max)", nullable: true),
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ExamDesignDraft", x => x.Id);
            t.ForeignKey(name: "FK_ExamDesignDraft_Offering_OfferingId", column: x => x.OfferingId, principalSchema: "lms", principalTable: "Offering", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamDesignDraft_CatalogCourse_CourseId", column: x => x.CourseId, principalSchema: "lms", principalTable: "CatalogCourse", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamDesignDraft_AspNetUsers_OwnerId", column: x => x.OwnerId, principalTable: "AspNetUsers", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_ExamDesignDraft_OfferingId_OwnerId_CreatedUtc", schema: "lms", table: "ExamDesignDraft", columns: ["OfferingId", "OwnerId", "CreatedUtc"]);
        migrationBuilder.CreateIndex(name: "IX_ExamDesignDraft_CourseId_OwnerId_CreatedUtc", schema: "lms", table: "ExamDesignDraft", columns: ["CourseId", "OwnerId", "CreatedUtc"]);
        migrationBuilder.CreateIndex(name: "IX_ExamDesignDraft_OwnerId", schema: "lms", table: "ExamDesignDraft", column: "OwnerId");
        migrationBuilder.CreateIndex(name: "IX_ExamDesignDraft_OfferingId_State_StartsUtc", schema: "lms", table: "ExamDesignDraft", columns: ["OfferingId", "State", "StartsUtc"]);
        migrationBuilder.CreateTable(name: "ExamDesignBankItem", schema: "lms", columns: t => new
        {
            Id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OwnerId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CourseId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OriginExamId = t.Column<Guid>(type: "uniqueidentifier", nullable: true),
            Level = t.Column<int>(type: "int", nullable: true),
            CreatedUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            Body = t.Column<byte[]>(type: "varbinary(max)", nullable: false),
            Answer = t.Column<byte[]>(type: "varbinary(max)", nullable: false),
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ExamDesignBankItem", x => x.Id);
            t.ForeignKey(name: "FK_ExamDesignBankItem_CatalogCourse_CourseId", column: x => x.CourseId, principalSchema: "lms", principalTable: "CatalogCourse", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamDesignBankItem_AspNetUsers_OwnerId", column: x => x.OwnerId, principalTable: "AspNetUsers", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_ExamDesignBankItem_CourseId_OwnerId_Level_CreatedUtc", schema: "lms", table: "ExamDesignBankItem", columns: ["CourseId", "OwnerId", "Level", "CreatedUtc"]);
        migrationBuilder.CreateIndex(name: "IX_ExamDesignBankItem_OwnerId", schema: "lms", table: "ExamDesignBankItem", column: "OwnerId");
        migrationBuilder.CreateTable(name: "ExamDesignGrant", schema: "lms", columns: t => new
        {
            UserId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            FacultyId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Role = t.Column<int>(type: "int", nullable: false),
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ExamDesignGrant", x => new { x.UserId, x.FacultyId, x.Role });
            t.ForeignKey(name: "FK_ExamDesignGrant_AspNetUsers_UserId", column: x => x.UserId, principalTable: "AspNetUsers", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamDesignGrant_Faculty_FacultyId", column: x => x.FacultyId, principalSchema: "lms", principalTable: "Faculty", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_ExamDesignGrant_FacultyId", schema: "lms", table: "ExamDesignGrant", column: "FacultyId");
        migrationBuilder.CreateTable(name: "ExamDesignAttempt", schema: "lms", columns: t => new
        {
            ExamId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            StudentId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Revision = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            DeadlineUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            ActiveSinceUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            SubmittedUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            Current = t.Column<int>(type: "int", nullable: false),
            Response = t.Column<byte[]>(type: "varbinary(max)", nullable: false),
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ExamDesignAttempt", x => new { x.ExamId, x.StudentId });
            t.ForeignKey(name: "FK_ExamDesignAttempt_ExamDesignDraft_ExamId", column: x => x.ExamId, principalSchema: "lms", principalTable: "ExamDesignDraft", principalColumn: "Id");
            t.ForeignKey(name: "FK_ExamDesignAttempt_AspNetUsers_StudentId", column: x => x.StudentId, principalTable: "AspNetUsers", principalColumn: "Id");
        });
        migrationBuilder.CreateIndex(name: "IX_ExamDesignAttempt_StudentId", schema: "lms", table: "ExamDesignAttempt", column: "StudentId");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ExamDesignAttempt", schema: "lms");
        migrationBuilder.DropTable(name: "ExamDesignGrant", schema: "lms");
        migrationBuilder.DropTable(name: "ExamDesignBankItem", schema: "lms");
        migrationBuilder.DropTable(name: "ExamDesignDraft", schema: "lms");
    }
}
