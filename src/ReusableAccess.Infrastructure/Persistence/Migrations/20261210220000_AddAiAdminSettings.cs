using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddAiAdminSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "AiProviderSetting", schema: "lms", columns: t => new
        {
            Id = t.Column<int>(type: "int", nullable: false),
            Enabled = t.Column<bool>(type: "bit", nullable: false),
            ProtectedApiKey = t.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
            Model = t.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
            SystemPrompt = t.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
            MaxOutputTokens = t.Column<int>(type: "int", nullable: false),
            TokenLimitField = t.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
            TimeoutSeconds = t.Column<int>(type: "int", nullable: false),
            Revision = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
            UpdatedUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
        }, constraints: t => t.PrimaryKey("PK_AiProviderSetting", x => x.Id));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "AiProviderSetting", schema: "lms");
}
