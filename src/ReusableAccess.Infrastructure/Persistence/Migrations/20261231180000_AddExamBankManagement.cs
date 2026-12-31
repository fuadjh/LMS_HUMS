using Microsoft.EntityFrameworkCore.Migrations;
namespace ReusableAccess.Infrastructure.Persistence.Migrations;
public partial class AddExamBankManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(name: "RetiredUtc", table: "ExamDesignBankItem", schema: "lms", type: "datetimeoffset", nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "ManagementRevision", table: "ExamDesignBankItem", schema: "lms", type: "uniqueidentifier", nullable: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ManagementRevision", table: "ExamDesignBankItem", schema: "lms");
        migrationBuilder.DropColumn(name: "RetiredUtc", table: "ExamDesignBankItem", schema: "lms");
    }
}
