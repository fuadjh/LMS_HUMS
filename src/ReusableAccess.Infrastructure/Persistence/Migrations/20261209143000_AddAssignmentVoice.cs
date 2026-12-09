using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddAssignmentVoice : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "VoiceId", schema: "lms", table: "AssessmentGrade",
            type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_AssessmentGrade_VoiceId", schema: "lms", table: "AssessmentGrade", column: "VoiceId");
        migrationBuilder.AddForeignKey(name: "FK_AssessmentGrade_Media_VoiceId", schema: "lms", table: "AssessmentGrade",
            column: "VoiceId", principalSchema: "lms", principalTable: "Media", principalColumn: "Id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_AssessmentGrade_Media_VoiceId", schema: "lms", table: "AssessmentGrade");
        migrationBuilder.DropIndex(name: "IX_AssessmentGrade_VoiceId", schema: "lms", table: "AssessmentGrade");
        migrationBuilder.DropColumn(name: "VoiceId", schema: "lms", table: "AssessmentGrade");
    }
}
