using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Contracts;
using ReusableAccess.Infrastructure.Academics;

namespace ReusableAccess.Api.Academics;

internal static class ExamBankEndpoints
{
    internal static void MapExamBank(this RouteGroupBuilder lms)
    {
        var bank = lms.MapGroup("/exam-bank");
        bank.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store, private";
            return await next(context);
        });
        bank.MapGet("/courses", async (ILmsExamBank service,CancellationToken ct) => Data(await service.Courses(ct))).WithName("lms.exam-bank.courses");
        bank.MapGet("/courses/{course:guid}/questions", async (Guid course,int? page,ILmsExamBank service,CancellationToken ct) => Data(await service.List(course,page ?? 1,ct))).WithName("lms.exam-bank.list");
        bank.MapGet("/courses/{course:guid}/questions/{id:guid}", async (Guid course,Guid id,ILmsExamBank service,CancellationToken ct) => Data(await service.Read(course,id,ct))).WithName("lms.exam-bank.read");
        bank.MapPost("/courses/{course:guid}/questions", async (Guid course,ExamQuestionEdit edit,ILmsExamBank service,CancellationToken ct) => Data(await service.Create(course,edit,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(1024*1024)).WithName("lms.exam-bank.create");
        bank.MapPost("/courses/{course:guid}/questions/{id:guid}", async (Guid course,Guid id,ExamQuestionEdit edit,ILmsExamBank service,CancellationToken ct) => Data(await service.Update(course,id,edit,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(1024*1024)).WithName("lms.exam-bank.update");
        bank.MapPost("/courses/{course:guid}/questions/{id:guid}/move", async (Guid course,Guid id,ExamQuestionMove edit,ILmsExamBank service,CancellationToken ct) => Data(await service.Move(course,id,edit,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(8192)).WithName("lms.exam-bank.move");
        bank.MapPost("/courses/{course:guid}/word/preview", async (Guid course,ExamWordInput edit,ILmsExamBank service,CancellationToken ct) => Data(await service.PreviewWord(course,edit,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(3*1024*1024), new LmsReadOnlyPost()).RequireRateLimiting("lms-sensitive").WithName("lms.exam-bank.word.preview");
        bank.MapPost("/courses/{course:guid}/word/commit", async (Guid course,ExamWordInput edit,ILmsExamBank service,CancellationToken ct) => Data(await service.CommitWord(course,edit,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(3*1024*1024)).RequireRateLimiting("lms-sensitive").WithName("lms.exam-bank.word.commit");
        bank.MapGet("/staff/me", async (ILmsExamBank service,CancellationToken ct) => Data(await service.OwnStaffScopes(ct))).WithName("lms.exam-bank.staff.me");
        var admin = bank.MapGroup("/staff/grants").RequireAuthorization("PlatformAdmin");
        admin.MapGet("/{faculty:guid}", async (Guid faculty,ILmsExamBank service,CancellationToken ct) => Data(await service.StaffGrants(faculty,ct))).WithName("lms.exam-bank.grants.read");
        admin.MapPost("", async (ExamStaffGrantEdit edit,ILmsExamBank service,CancellationToken ct) => Data(await service.SetStaffGrant(edit,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(8192)).WithName("lms.exam-bank.grants.write");
    }
    private static IResult Data<T>(T value) => Results.Ok(new { data = value });
}
