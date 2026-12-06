using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddOfferingTitleStyleAndTemplateEditions : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        const string schema = "lms";
        m.AddColumn<int>(name: "Edition", table: "TemplateVersion", schema: schema, type: "int", nullable: false, defaultValue: 1);
        m.AddColumn<string>(name: "DisplayTitle", table: "TemplateVersion", schema: schema, type: "nvarchar(180)", maxLength: 180, nullable: true);
        // V2 kept the title in the immutable document. Leave V1/invalid documents untouched.
        m.Sql("""
            EXEC (N'UPDATE [v] SET [DisplayTitle] = [old].[Title]
            FROM [lms].[TemplateVersion] AS [v]
            CROSS APPLY (VALUES (CASE WHEN ISJSON([v].[Snapshot]) = 1 THEN [v].[Snapshot] ELSE N''{}'' END)) AS [doc]([SafeJson])
            CROSS APPLY (VALUES (JSON_VALUE([doc].[SafeJson], ''$.Title''))) AS [old]([Title])
            WHERE JSON_VALUE([doc].[SafeJson], ''$.Format'') = N''2'' AND DATALENGTH([old].[Title]) BETWEEN 2 AND 360;');
            """);
        m.CreateIndex(name: "IX_TemplateVersion_TemplateId_Number_Edition", schema: schema, table: "TemplateVersion",
            columns: ["TemplateId", "Number", "Edition"], unique: true);
        m.DropIndex(name: "IX_TemplateVersion_TemplateId_Number", table: "TemplateVersion", schema: schema);

        m.AddColumn<string>(name: "TitleCardColor", table: "Offering", schema: schema, type: "nvarchar(7)", maxLength: 7, nullable: true);
        m.AddColumn<Guid>(name: "TitleCardImageId", table: "Offering", schema: schema, type: "uniqueidentifier", nullable: true);
        m.AddColumn<Guid>(name: "RestoredTemplateVersionId", table: "Offering", schema: schema, type: "uniqueidentifier", nullable: true);
        m.CreateIndex(name: "IX_Offering_TitleCardImageId", table: "Offering", schema: schema, column: "TitleCardImageId");
        m.CreateIndex(name: "IX_Offering_RestoredTemplateVersionId", table: "Offering", schema: schema, column: "RestoredTemplateVersionId");
        m.AddForeignKey(name: "FK_Offering_Media_TitleCardImageId", table: "Offering", schema: schema, column: "TitleCardImageId",
            principalTable: "Media", principalSchema: schema, principalColumn: "Id", onDelete: ReferentialAction.NoAction);
        m.AddForeignKey(name: "FK_Offering_TemplateVersion_RestoredTemplateVersionId", table: "Offering", schema: schema, column: "RestoredTemplateVersionId",
            principalTable: "TemplateVersion", principalSchema: schema, principalColumn: "Id", onDelete: ReferentialAction.NoAction);
    }

    protected override void Down(MigrationBuilder m) => throw new NotSupportedException(
        "Restore a verified backup of SQL Server and private storage; an automatic downgrade can lose template editions and title-card references.");
}
