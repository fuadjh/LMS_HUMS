using MediatR;
using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class OfferingWorkspaceEndpoints
{
    internal static void MapOfferingWorkspace(this RouteGroupBuilder r)
    {
        r.MapGet("/offerings/{id:guid}/assignments", (Guid id, string view, ISender s, CancellationToken ct) =>
            Send(s, new GetOfferingAssignmentsQuery(id, view), ct)).WithName("lms.assignment.list");
        r.MapGet("/offerings/{id:guid}/assignments/{assessment:guid}/analytics", (Guid id, Guid assessment, ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetOfferingQuizAnalysisQuery(id, assessment), ct);
        }).WithName("lms.assignment.quiz.analytics").RequireRateLimiting("lms-sensitive");
        r.MapGet("/offerings/{id:guid}/assignments/{assessment:guid}", (Guid id, Guid assessment, string view, ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetOfferingAssignmentQuery(id, assessment, view), ct);
        }).WithName("lms.assignment.detail");
        r.MapPost("/offerings/{id:guid}/assignments", (Guid id, AssessmentEdit body, ISender s, CancellationToken ct) =>
            Send(s, new SaveOfferingAssignmentCommand(id, body), ct))
            .WithMetadata(new RequestSizeLimitAttribute(750_000)).WithName("lms.assignment.save");
        r.MapPost("/offerings/{id:guid}/assignments/{assessment:guid}/publish", (Guid id, Guid assessment, PublishAssessmentInput body, ISender s, CancellationToken ct) =>
            Send(s, new PublishOfferingAssignmentCommand(id, assessment, body), ct)).WithName("lms.assignment.publish");
        r.MapPost("/offerings/{id:guid}/assignments/{assessment:guid}/extend", (Guid id, Guid assessment, ExtendAssignmentInput body, ISender s, CancellationToken ct) =>
            Send(s, new ExtendOfferingAssignmentCommand(id, assessment, body), ct)).WithName("lms.assignment.extend");
        r.MapGet("/teaching/assignment-queue", (ISender s, CancellationToken ct) =>
            Send(s, new GetAssignmentQueueQuery(), ct)).WithName("lms.assignment.queue");
        r.MapGet("/offerings/{id:guid}/student-evaluation", (Guid id, int? page, string? search, ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetStudentEvaluationQuery(id, new(page ?? 1, LmsTablePage.DefaultSize), search), ct);
        }).WithName("lms.student.evaluation");
        r.MapGet("/offerings/{id:guid}/student-evaluation.xlsx",
            (Guid id, string? search, decimal? content, decimal? assignment, decimal? quiz, ISender s, HttpContext c, CancellationToken ct) =>
                StudentEvaluationWorkbook.Download(id, search, new(content, assignment, quiz), s, c, ct))
            .WithName("lms.student.evaluation.export").RequireRateLimiting("lms-sensitive");
        var review = r.MapGroup("/offerings/{id:guid}/assignment-review");
        review.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(context);
        });
        review.MapGet("", (Guid id, bool? pending, string? search, int? page, int? size, ISender s, CancellationToken ct) =>
            Send(s, new GetOfferingAssignmentReviewQuery(id, pending ?? true, search,
                new(page ?? 1, size ?? LmsTablePage.DefaultSize)), ct)).WithName("lms.assignment.review.list");
        review.MapGet("/{submission:guid}", (Guid id, Guid submission, ISender s, CancellationToken ct) =>
            Send(s, new GetOfferingAssignmentReviewDetailQuery(id, submission), ct)).WithName("lms.assignment.review.detail");
        review.MapPost("/{submission:guid}/grade", (Guid id, Guid submission, AssignmentReviewGradeInput input, ISender s, CancellationToken ct) =>
            Send(s, new SaveOfferingAssignmentReviewGradeCommand(id, submission, input), ct))
            .WithMetadata(new RequestSizeLimitAttribute(64_000)).WithName("lms.assignment.review.grade");
        r.MapGet("/offerings/{id:guid}/assignments/{assessment:guid}/template-source", (Guid id, Guid assessment, ISender s, CancellationToken ct) =>
            Send(s, new GetAssignmentTemplateSourceQuery(id, assessment), ct)).WithName("lms.assignment.template.source");
        r.MapGet("/assignment-templates", (string? search, int? page, ISender s, CancellationToken ct) =>
            Send(s, new GetAssignmentTemplatesQuery(search, page ?? 1), ct)).WithName("lms.assignment.template.read");
        r.MapPost("/assignment-templates", (AssignmentTemplateInput body, ISender s, CancellationToken ct) =>
            Send(s, new SaveAssignmentTemplateCommand(body), ct))
            .WithMetadata(new RequestSizeLimitAttribute(450_000)).WithName("lms.assignment.template.save");
        r.MapGet("/offerings/{id:guid}/discussion", (Guid id, string view, int? page, ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetOfferingDiscussionQuery(id, view, page ?? 1), ct);
        }).WithName("lms.course-discussion.read");
        r.MapPost("/offerings/{id:guid}/discussion", (Guid id, string view, CourseDiscussionPost body, ISender s, CancellationToken ct) =>
            Send(s, new PostOfferingDiscussionCommand(id, view, body), ct))
            .WithMetadata(new RequestSizeLimitAttribute(16_000)).WithName("lms.course-discussion.post");
    }

    private static async Task<IResult> Send<T>(ISender mediator, IRequest<T> request, CancellationToken ct)
        => Results.Ok(new { data = await mediator.Send(request, ct) });
}
