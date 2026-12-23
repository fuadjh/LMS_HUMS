using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

public partial class AddOnlineExamResults : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(name: "ResultsCloseUtc", schema: "lms", table: "ExamDesignDraft", type: "datetimeoffset", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "ResultsPublishedUtc", schema: "lms", table: "ExamDesignDraft", type: "datetimeoffset", nullable: true);
        migrationBuilder.AddColumn<bool>(name: "AutoPublishResults", schema: "lms", table: "ExamDesignDraft", type: "bit", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<decimal>(name: "ResultScore", schema: "lms", table: "ExamDesignAttempt", type: "decimal(9,2)", nullable: true, precision: 9, scale: 2);
        migrationBuilder.AddColumn<string>(name: "AppealText", schema: "lms", table: "ExamDesignAttempt", type: "nvarchar(1500)", nullable: true, maxLength: 1500);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "AppealedUtc", schema: "lms", table: "ExamDesignAttempt", type: "datetimeoffset", nullable: true);
        migrationBuilder.AddColumn<string>(name: "AppealReply", schema: "lms", table: "ExamDesignAttempt", type: "nvarchar(1500)", nullable: true, maxLength: 1500);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "AppealAnsweredUtc", schema: "lms", table: "ExamDesignAttempt", type: "datetimeoffset", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ResultsCloseUtc", schema: "lms", table: "ExamDesignDraft");
        migrationBuilder.DropColumn(name: "ResultsPublishedUtc", schema: "lms", table: "ExamDesignDraft");
        migrationBuilder.DropColumn(name: "AutoPublishResults", schema: "lms", table: "ExamDesignDraft");
        migrationBuilder.DropColumn(name: "ResultScore", schema: "lms", table: "ExamDesignAttempt");
        migrationBuilder.DropColumn(name: "AppealText", schema: "lms", table: "ExamDesignAttempt");
        migrationBuilder.DropColumn(name: "AppealedUtc", schema: "lms", table: "ExamDesignAttempt");
        migrationBuilder.DropColumn(name: "AppealReply", schema: "lms", table: "ExamDesignAttempt");
        migrationBuilder.DropColumn(name: "AppealAnsweredUtc", schema: "lms", table: "ExamDesignAttempt");
    }
}
