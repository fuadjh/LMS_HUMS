using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class ExamAnswerSheetEndpoints
{
    internal static void MapExamAnswerSheet(this RouteGroupBuilder r)
    {
        var routes = r.MapGroup("/exam-design/offering/{offering:guid}/exam/{exam:guid}/results/answer-sheet");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(context);
        });
        routes.MapPost("", async (Guid offering, Guid exam, ExamAnswerSheetPolicyInput input, IExamAnswerSheetSettings settings, CancellationToken ct) =>
            Results.Ok(new { data = await settings.SetAnswerSheetPolicy(offering, exam, input, ct) }))
            .WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.answersheet.policy");
        routes.MapPost("/extend", async (Guid offering, Guid exam, ExamAnswerSheetExtensionInput input, IExamAnswerSheetSettings settings, CancellationToken ct) =>
            Results.Ok(new { data = await settings.ExtendAnswerSheet(offering, exam, input, ct) }))
            .WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.answersheet.extend");
    }
}
