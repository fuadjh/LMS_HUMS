using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddStudyMediaAndDiscussion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "SubtitleFa", table: "LearningMaterial", schema: "lms", type: "nvarchar(max)", nullable: true);
        migrationBuilder.AddColumn<string>(name: "SubtitleEn", table: "LearningMaterial", schema: "lms", type: "nvarchar(max)", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "InlineImageId", table: "LearningMaterial", schema: "lms", type: "uniqueidentifier", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "PrivateStudentId", table: "CourseDiscussionMessage", schema: "lms", type: "uniqueidentifier", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "VoiceId", table: "CourseDiscussionMessage", schema: "lms", type: "uniqueidentifier", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "ReplyToId", table: "CourseDiscussionMessage", schema: "lms", type: "uniqueidentifier", nullable: true);
        migrationBuilder.AddColumn<string>(name: "ClipJson", table: "CourseDiscussionMessage", schema: "lms", type: "nvarchar(1500)", nullable: true, maxLength: 1500);
        migrationBuilder.CreateTable(name: "VideoReminder", schema: "lms", columns: t => new
        {
            Id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OwnerId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            OfferingId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            LessonId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            MaterialKey = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            FileId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            StartSecond = t.Column<int>(type: "int", nullable: false),
            EndSecond = t.Column<int>(type: "int", nullable: false),
            Note = t.Column<string>(type: "nvarchar(1000)", nullable: false, maxLength: 1000),
            Title = t.Column<string>(type: "nvarchar(180)", nullable: false, maxLength: 180),
            CreatedUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
        }, constraints: t => t.PrimaryKey("PK_VideoReminder", x => x.Id));
        migrationBuilder.CreateIndex(name: "IX_VideoReminder_OwnerId_OfferingId_CreatedUtc", schema: "lms", table: "VideoReminder", columns: new[] { "OwnerId", "OfferingId", "CreatedUtc" });
        migrationBuilder.CreateIndex(name: "IX_CourseDiscussionMessage_VoiceId", schema: "lms", table: "CourseDiscussionMessage", column: "VoiceId", unique: true, filter: "[VoiceId] IS NOT NULL");
        migrationBuilder.CreateIndex(name: "IX_LearningMaterial_InlineImageId", schema: "lms", table: "LearningMaterial", column: "InlineImageId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VideoReminder", schema: "lms");
        migrationBuilder.DropIndex(name: "IX_CourseDiscussionMessage_VoiceId", table: "CourseDiscussionMessage", schema: "lms");
        migrationBuilder.DropIndex(name: "IX_LearningMaterial_InlineImageId", table: "LearningMaterial", schema: "lms");
        migrationBuilder.DropColumn(name: "SubtitleFa", table: "LearningMaterial", schema: "lms");
        migrationBuilder.DropColumn(name: "SubtitleEn", table: "LearningMaterial", schema: "lms");
        migrationBuilder.DropColumn(name: "InlineImageId", table: "LearningMaterial", schema: "lms");
        migrationBuilder.DropColumn(name: "PrivateStudentId", table: "CourseDiscussionMessage", schema: "lms");
        migrationBuilder.DropColumn(name: "VoiceId", table: "CourseDiscussionMessage", schema: "lms");
        migrationBuilder.DropColumn(name: "ReplyToId", table: "CourseDiscussionMessage", schema: "lms");
        migrationBuilder.DropColumn(name: "ClipJson", table: "CourseDiscussionMessage", schema: "lms");
    }
}
