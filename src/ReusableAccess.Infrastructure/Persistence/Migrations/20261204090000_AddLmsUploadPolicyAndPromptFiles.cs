using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddLmsUploadPolicyAndPromptFiles : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        const string schema = "lms";
        m.CreateTable(name: "UploadPolicySetting", schema: schema, columns: t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false),
            Revision = t.Column<Guid>("uniqueidentifier", nullable: false),
            ContentFileBytes = t.Column<long>("bigint", nullable: false),
            PromptCount = t.Column<int>("int", nullable: false),
            PromptFileBytes = t.Column<long>("bigint", nullable: false),
            PromptTotalBytes = t.Column<long>("bigint", nullable: false),
            SubmissionCount = t.Column<int>("int", nullable: false),
            SubmissionFileBytes = t.Column<long>("bigint", nullable: false),
            SubmissionTotalBytes = t.Column<long>("bigint", nullable: false)
        }, constraints: t => t.PrimaryKey("PK_UploadPolicySetting", x => x.Id));

        m.CreateTable(name: "AssignmentPromptFile", schema: schema, columns: t => new
        {
            AssessmentId = t.Column<Guid>("uniqueidentifier", nullable: false),
            MediaId = t.Column<Guid>("uniqueidentifier", nullable: false)
        }, constraints: t => t.PrimaryKey("PK_AssignmentPromptFile", x => new { x.AssessmentId, x.MediaId }));
        m.CreateIndex("IX_AssignmentPromptFile_MediaId", "AssignmentPromptFile", "MediaId", schema: schema, unique: true);
        m.AddForeignKey("FK_AssignmentPromptFile_Assessment_AssessmentId", "AssignmentPromptFile", "AssessmentId", "Assessment",
            schema: schema, principalSchema: schema, principalColumn: "Id", onDelete: ReferentialAction.NoAction);
        m.AddForeignKey("FK_AssignmentPromptFile_Media_MediaId", "AssignmentPromptFile", "MediaId", "Media",
            schema: schema, principalSchema: schema, principalColumn: "Id", onDelete: ReferentialAction.NoAction);
    }

    protected override void Down(MigrationBuilder m) => throw new NotSupportedException("Restore a verified backup of SQL Server and private storage to roll back this LMS migration.");
}
