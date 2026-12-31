using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class ExamBankManagementEndpoints
{
    private static IResult Data<T>(T value) => Results.Ok(new { data = value });
    internal static void MapExamBankManagement(this RouteGroupBuilder lms)
    {
        var bank = lms.MapGroup("/exam-banks");
        bank.AddEndpointFilter(async (c,next) =>
        {
            c.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(c);
        });
        bank.MapGet("", async (IExamBankManagement s, CancellationToken ct) => Data(await s.BankCourses(ct))).WithName("lms.exam.bank.courses");
        var course = bank.MapGroup("/{course:guid}");
        course.MapGet("", async (Guid course, int? page, bool? retired, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.BankEntries(course, page ?? 1, retired ?? false, ct))).WithName("lms.exam.bank.rows");
        course.MapGet("/browse", async (Guid course, int? page, bool? retired, string? term, int? difficulty, bool? scenario,
            string? topic, bool? topics, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.BrowseBank(course, page ?? 1, retired ?? false, term, difficulty, scenario, topic, topics ?? false, ct)))
            .WithName("lms.exam.bank.browse");
        course.MapGet("/export-parts", async (Guid course, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.BankExportParts(course, ct))).WithName("lms.exam.bank.exportparts").RequireRateLimiting("lms-sensitive");
        var ai = course.MapGroup("/ai");
        ai.MapGet("/capabilities", async (Guid course, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.BankAiCapabilities(course, ct))).WithName("lms.exam.bank.ai.capabilities");
        ai.MapPost("/source", async (Guid course, ExamDesignUpload input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.ExtractBankAiSource(course, input, ct)))
            .WithMetadata(new RequestSizeLimitAttribute(3 * 1024 * 1024), new LmsReadOnlyPost())
            .RequireRateLimiting("lms-sensitive").WithName("lms.exam.bank.ai.source");
        ai.MapPost("/samples", async (Guid course, ExamBankAiSampleRequest input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.PreviewBankAiSamples(course, input, ct)))
            .WithMetadata(new RequestSizeLimitAttribute(4096), new LmsReadOnlyPost()).WithName("lms.exam.bank.ai.samples");
        ai.MapPost("/generate", async (Guid course, ExamBankAiGenerate input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.GenerateBankAi(course, input, ct)))
            .WithMetadata(new RequestSizeLimitAttribute(131_072))
            .RequireRateLimiting("lms-ai").WithName("lms.exam.bank.ai.generate");
        ai.MapPost("/save", async (Guid course, ExamBankAiSave input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.SaveBankAi(course, input, ct)))
            .WithMetadata(new RequestSizeLimitAttribute(300_000)).WithName("lms.exam.bank.ai.save");
        course.MapPost("/item", async (Guid course, ExamBankCreate input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.CreateBankEntry(course, input, ct))).WithMetadata(new RequestSizeLimitAttribute(300_000)).WithName("lms.exam.bank.create");
        course.MapGet("/item/{id:guid}", async (Guid course, Guid id, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.BankEdit(course, id, ct))).WithName("lms.exam.bank.edit");
        course.MapPost("/item/{id:guid}", async (Guid course, Guid id, ExamBankUpdate input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.UpdateBankEntry(course, id, input, ct))).WithMetadata(new RequestSizeLimitAttribute(300_000)).WithName("lms.exam.bank.update");
        course.MapPost("/item/{id:guid}/retire", async (Guid course, Guid id, ExamBankRetire input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.RetireBankEntry(course, id, input, ct))).WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.exam.bank.retire");
        course.MapGet("/bank.xlsx", async (Guid course, int? part, IExamBankManagement s, CancellationToken ct) =>
            Results.File(await s.ExportBank(course, part ?? 1, ct), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"question-bank-{course:N}-{part ?? 1}.xlsx"))
            .WithName("lms.exam.bank.export").RequireRateLimiting("lms-sensitive");
        course.MapPost("/import/preview", async (Guid course, ExamBankWorkbookInput input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.ImportBank(course, input, false, ct))).WithMetadata(new RequestSizeLimitAttribute(3_000_000), new LmsReadOnlyPost())
            .WithName("lms.exam.bank.import.preview").RequireRateLimiting("lms-sensitive");
        course.MapPost("/import", async (Guid course, ExamBankWorkbookInput input, IExamBankManagement s, CancellationToken ct) =>
            Data(await s.ImportBank(course, input, true, ct))).WithMetadata(new RequestSizeLimitAttribute(3_000_000))
            .WithName("lms.exam.bank.import.apply").RequireRateLimiting("lms-sensitive");
    }
}
