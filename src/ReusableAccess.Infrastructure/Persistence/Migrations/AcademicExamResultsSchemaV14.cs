using System;
using Microsoft.EntityFrameworkCore;

namespace ReusableAccess.Infrastructure.Persistence.Migrations;

internal static class AcademicExamResultsSchemaV14
{
    internal static void Build(ModelBuilder model)
    {
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignDraft", b =>
        {
            b.Property<DateTimeOffset?>("ResultsCloseUtc").HasColumnType("datetimeoffset");
            b.Property<DateTimeOffset?>("ResultsPublishedUtc").HasColumnType("datetimeoffset");
            b.Property<bool>("AutoPublishResults").HasColumnType("bit");
        });
        model.Entity("ReusableAccess.Domain.Academics.ExamDesignAttempt", b =>
        {
            b.Property<decimal?>("ResultScore").HasColumnType("decimal(9,2)").HasPrecision(9,2);
            b.Property<string>("AppealText").HasColumnType("nvarchar(1500)").HasMaxLength(1500);
            b.Property<DateTimeOffset?>("AppealedUtc").HasColumnType("datetimeoffset");
            b.Property<string>("AppealReply").HasColumnType("nvarchar(1500)").HasMaxLength(1500);
            b.Property<DateTimeOffset?>("AppealAnsweredUtc").HasColumnType("datetimeoffset");
        });
    }
}
