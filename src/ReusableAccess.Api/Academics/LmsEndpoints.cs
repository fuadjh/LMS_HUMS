using MediatR;
using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Academics;

namespace ReusableAccess.Api.Academics;

public static class LmsEndpoints
{
    private static async Task<IResult> Send<T>(ISender sender, IRequest<T> request, CancellationToken ct)
        => Results.Ok(new { data = await sender.Send(request, ct) });

    private static async Task<IResult> SaveCatalog(string kind, CatalogEdit input, ISender sender, CancellationToken ct)
    {
        var result = await sender.Send(new SaveCatalogCommand(kind, input), ct);
        if (result.Id is { } id) return Results.Ok(new { data = id });

        return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "درخواست انجام نشد",
            detail: CatalogSaveResult.DuplicateCourseCodeMessage);
    }

    public static IEndpointRouteBuilder MapUniversityLms(this IEndpointRouteBuilder app)
    {
        var transportCap = UploadLimits.TransportCap(app.ServiceProvider.GetRequiredService<IConfiguration>()[UploadLimits.TransportKey]);
        var r = app.MapGroup("/api/lms").RequireAuthorization("AccessApi");
        r.MapGet("/me", (ISender s, CancellationToken ct) => Send(s, new GetLmsHomeQuery(), ct)).WithName("lms.me");
        r.MapGet("/branding", (ISender s, CancellationToken ct) =>
            Send(s, new GetPanelBranding(), ct)).WithName("lms.panel.branding.read");
        r.MapGet("/student-dashboard", (int? page, ISender s, CancellationToken ct) =>
            Send(s, new GetStudentDashboard(page ?? 1), ct)).WithName("lms.dashboard.student");
        r.MapPost("/student-dashboard/seen", (StudentDashboardReceipt input, ISender s, CancellationToken ct) =>
            Send(s, new MarkStudentDashboardSeen(input), ct)).WithMetadata(new RequestSizeLimitAttribute(8 * 1024)).WithName("lms.dashboard.seen");
        r.MapGet("/student-dashboard/branding", (ISender s, CancellationToken ct) =>
            Send(s, new GetDashboardBranding(), ct)).RequireAuthorization("PlatformAdmin").WithName("lms.dashboard.branding.read");
        r.MapPost("/student-dashboard/branding", (UniversityBrandingEdit input, ISender s, CancellationToken ct) =>
            Send(s, new SaveDashboardBranding(input), ct)).RequireAuthorization("PlatformAdmin").WithMetadata(new RequestSizeLimitAttribute(192 * 1024)).WithName("lms.dashboard.branding.save");
        r.MapGet("/catalog/{kind}", (string kind, ISender s, CancellationToken ct) => Send(s, new GetCatalogQuery(kind), ct)).WithName("lms.catalog.read");
        r.MapPost("/catalog/{kind}", SaveCatalog).WithName("lms.catalog.write");
        r.MapGet("/grants", (ISender s, CancellationToken ct) => Send(s, new GetAcademicGrantsQuery(), ct)).RequireAuthorization("PlatformAdmin").WithName("lms.grants.read");
        r.MapPost("/grants", (ScopeGrantEdit input, ISender s, CancellationToken ct) => Send(s, new SetAcademicGrantCommand(input), ct)).RequireAuthorization("PlatformAdmin").WithName("lms.grants.write");

        r.MapGet("/people/{kind}", (string kind, Guid? scopeId, string? search, ISender s, CancellationToken ct) => Send(s, new GetPeopleQuery(kind, scopeId, search), ct)).WithName("lms.people.read");
        r.MapPost("/people/{kind}/probe", (string kind, ProbeInput input, ISender s, CancellationToken ct) => Send(s, new ProbeProfileQuery(kind, input), ct)).WithName("lms.people.probe").RequireRateLimiting("lms-sensitive");
        r.MapPost("/people/{kind}", (string kind, ProfileEdit input, ISender s, CancellationToken ct) => Send(s, new SaveProfileCommand(kind, input), ct)).WithName("lms.people.write");
        r.MapPost("/people/{kind}/{id:guid}/active/{active:bool}", (string kind, Guid id, bool active, ISender s, CancellationToken ct) => Send(s, new SetProfileActiveCommand(kind, id, active), ct)).WithName("lms.people.active");
        r.MapGet("/study/{id:guid}", (Guid id, ISender s, CancellationToken ct) => Send(s, new GetAcademicHistoryQuery(id), ct)).WithName("lms.people.history");
        r.MapPost("/import/{kind}/{mediaId:guid}/{scopeId:guid}/{apply:bool}", (string kind, Guid mediaId, Guid scopeId, bool apply, ISender s, CancellationToken ct) =>
            Send(s, new ImportProfilesCommand(kind, mediaId, scopeId, apply), ct)).WithName("lms.people.import").RequireRateLimiting("lms-sensitive");

        r.MapGet("/admin-tables/offerings", (Guid? termId, Guid? cohortId, string? search, int? page, int? size, ISender s, CancellationToken ct) =>
            Send(s, new ReadAdminOfferingsQuery(new("admin", termId, cohortId, false, search), new(page ?? 1, size ?? LmsTablePage.DefaultSize)), ct)).WithName("lms.offering.table");
        r.MapGet("/admin-tables/people/{kind}", (string kind, Guid? scopeId, string? search, int? page, int? size, ISender s, CancellationToken ct) =>
            Send(s, new ReadAdminPeopleQuery(kind, scopeId, search, new(page ?? 1, size ?? LmsTablePage.DefaultSize)), ct)).WithName("lms.people.table");
        r.MapGet("/academic-import/{kind}/preview", (string kind, Guid mediaId, Guid majorId, Guid? termId, ISender s, CancellationToken ct) =>
            Send(s, new PreviewAcademicWorkbookQuery(kind, new(mediaId, majorId, termId)), ct)).WithName("lms.academic-import.preview").RequireRateLimiting("lms-sensitive");
        r.MapPost("/academic-import/{kind}", (string kind, AcademicWorkbookInput input, ISender s, CancellationToken ct) =>
            Send(s, new ApplyAcademicWorkbookCommand(kind, input), ct)).WithName("lms.academic-import.apply").RequireRateLimiting("lms-sensitive");
        r.MapGet("/offerings", (string view, Guid? termId, Guid? cohortId, bool? mine, string? search, ISender s, CancellationToken ct) =>
            Send(s, new GetOfferingsQuery(new(view, termId, cohortId, mine == true, search)), ct)).WithName("lms.offerings.read");
        r.MapGet("/offerings/{id:guid}", (Guid id, string view, bool? includeContent, ISender s, CancellationToken ct) =>
            Send(s, new GetOfferingQuery(id, view, includeContent ?? true), ct)).WithName("lms.offering.read");
        r.MapPost("/offerings", (OfferingEdit input, ISender s, CancellationToken ct) => Send(s, new SaveOfferingCommand(input), ct)).WithName("lms.offering.assign");
        r.MapPost("/offerings/{id:guid}/co-teachers", (Guid id, CoTeacherEdit input, ISender s, CancellationToken ct) => Send(s, new SetCoTeacherCommand(id, input), ct)).WithName("lms.offering.co-teacher");
        r.MapPost("/offerings/{id:guid}/content/{kind}", (Guid id, string kind, SectionEdit input, ISender s, CancellationToken ct) => Send(s, new SaveSectionCommand(id, kind, input), ct)).WithName("lms.content.write");
        r.MapPost("/offerings/{id:guid}/chapters/{chapter:guid}/publish", (Guid id, Guid chapter, ISender s, CancellationToken ct) => Send(s, new PublishChapterCommand(id, chapter), ct)).WithName("lms.chapter.publish");
        r.MapGet("/offerings/{id:guid}/template-options", (Guid id, string? search, int? page, ISender s, CancellationToken ct) =>
            Send(s, new GetOfferingTemplateOptionsQuery(id, search, page ?? 1), ct)).WithName("lms.offering.template-options");
        r.MapPost("/offerings/{id:guid}/title-style", (Guid id, OfferingTitleStyleEdit input, ISender s, CancellationToken ct) =>
            Send(s, new SaveOfferingTitleStyleCommand(id, input), ct))
            .WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.offering.title-style");
        r.MapGet("/templates", (ISender s, CancellationToken ct) => Send(s, new GetTemplatesQuery(), ct)).WithName("lms.template.read");
        r.MapPost("/offerings/{id:guid}/templates/save", (Guid id, TemplateSave input, ISender s, CancellationToken ct) => Send(s, new SaveTemplateCommand(id, input), ct)).WithName("lms.template.save");
        r.MapPost("/offerings/{id:guid}/templates/apply", (Guid id, TemplateApply input, ISender s, CancellationToken ct) => Send(s, new ApplyTemplateCommand(id, input), ct)).WithName("lms.template.apply");

        r.MapPost("/offerings/{id:guid}/join", (Guid id, ISender s, CancellationToken ct) => Send(s, new JoinOfferingCommand(id), ct)).WithName("lms.enrollment.join");
        r.MapPost("/enrollments/{id:guid}/withdraw", (Guid id, ISender s, CancellationToken ct) => Send(s, new WithdrawMyEnrollmentCommand(id), ct)).WithName("lms.enrollment.withdraw");
        r.MapPost("/enrollments/{id:guid}/remove", (Guid id, RemoveEnrollmentInput input, ISender s, CancellationToken ct) => Send(s, new RemoveEnrollmentAsAdminCommand(id, input), ct)).WithName("lms.enrollment.remove");
        r.MapGet("/offerings/{id:guid}/roster", (Guid id, string view, ISender s, CancellationToken ct) => Send(s, new GetOfferingRosterQuery(id, view), ct)).WithName("lms.enrollment.roster");
        r.MapPost("/offerings/{id:guid}/roster/preview", (Guid id, string view, RosterEnrollmentInput input, ISender s, CancellationToken ct) =>
            Send(s, new PreviewOfferingRosterEnrollmentQuery(id, view, input), ct))
            .WithMetadata(new RequestSizeLimitAttribute(8192), new LmsReadOnlyPost()).WithName("lms.enrollment.roster.preview").RequireRateLimiting("lms-sensitive");
        r.MapPost("/offerings/{id:guid}/roster/apply", (Guid id, string view, RosterEnrollmentInput input, ISender s, CancellationToken ct) =>
            Send(s, new ApplyOfferingRosterEnrollmentCommand(id, view, input), ct))
            .WithMetadata(new RequestSizeLimitAttribute(8192)).WithName("lms.enrollment.roster.apply").RequireRateLimiting("lms-sensitive");
        r.MapPost("/lessons/{id:guid}/done", (Guid id, ISender s, CancellationToken ct) => Send(s, new MarkLessonDoneCommand(id), ct)).WithName("lms.lesson.done");
        r.MapGet("/enrollments/{id:guid}/history", (Guid id, string view, ISender s, CancellationToken ct) => Send(s, new GetEnrollmentHistoryQuery(id, view), ct)).WithName("lms.enrollment.history");
        r.MapGet("/transcript", (ISender s, CancellationToken ct) => Send(s, new GetTranscriptQuery(), ct)).WithName("lms.transcript.read");

        r.MapGet("/assessments/{id:guid}/work", (Guid id, string view, ISender s, CancellationToken ct) => Send(s, new GetAssessmentWorkQuery(id, view), ct)).WithName("lms.grading.work");
        r.MapPost("/assessments/{id:guid}/work", (Guid id, AttemptInput input, ISender s, CancellationToken ct) => Send(s, new SubmitAssessmentCommand(id, input), ct))
            .WithMetadata(new RequestSizeLimitAttribute(500_000)).WithName("lms.assessment.submit");
        r.MapPost("/submissions/{id:guid}/grade", (Guid id, GradeEdit input, ISender s, CancellationToken ct) => Send(s, new SaveAssessmentGradeCommand(id, input), ct)).WithName("lms.grading.assessment");
        r.MapGet("/enrollments/{id:guid}/grade", (Guid id, ISender s, CancellationToken ct) => Send(s, new GetFinalGradesQuery(id), ct)).WithName("lms.grading.final-history");
        r.MapPost("/enrollments/{id:guid}/grade", (Guid id, GradeEdit input, ISender s, CancellationToken ct) => Send(s, new SaveFinalGradeCommand(id, input), ct)).WithName("lms.grading.final");

        r.MapGet("/calendar", (string view, DateTimeOffset fromUtc, DateTimeOffset toUtc, ISender s, CancellationToken ct) =>
            Send(s, new GetLmsCalendarQuery(view, fromUtc, toUtc), ct)).WithName("lms.calendar.read");
        r.MapGet("/notices", (ISender s, CancellationToken ct) => Send(s, new GetLmsNoticesQuery(), ct)).WithName("lms.notice.read");
        r.MapPost("/notices/{id:guid}/read", (Guid id, ISender s, CancellationToken ct) => Send(s, new ReadLmsNoticeCommand(id), ct)).WithName("lms.notice.acknowledge");
        r.MapGet("/chat", (Guid? recipientId, DateTimeOffset? beforeUtc, ISender s, CancellationToken ct) => Send(s, new GetCohortChatQuery(recipientId, beforeUtc), ct)).WithName("lms.chat.read");
        r.MapPost("/chat", (ChatPost input, ISender s, CancellationToken ct) => Send(s, new SendCohortMessageCommand(input), ct)).WithName("lms.chat.send");

        r.MapGet("/upload-limits", (ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetLmsUploadPolicyQuery(), ct);
        }).WithName("lms.upload.limits");
        var limits = r.MapGroup("/settings/uploads").RequireAuthorization("PlatformAdmin");
        limits.MapGet("", (ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetLmsUploadPolicyQuery(), ct);
        }).WithName("lms.upload.settings.read");
        limits.MapPost("", (LmsUploadPolicyEdit input, ISender s, CancellationToken ct) =>
            Send(s, new SaveLmsUploadPolicyCommand(input), ct))
            .WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.upload.settings.write");
        r.MapPost("/uploads", async (UploadStart input, ISender s, HttpContext context, CancellationToken ct) =>
        {
            var ticket = await s.Send(new StartLmsUploadCommand(input), ct);
            if (ticket.State == UploadState.Rejected) OperationalAudit.Outcome(context, "rejected");
            return Results.Ok(new { data = ticket });
        }).WithName("lms.upload.start").RequireRateLimiting("lms-sensitive");
        r.MapGet("/uploads/{id:guid}", (Guid id, ISender s, CancellationToken ct) => Send(s, new GetLmsUploadQuery(id), ct)).WithName("lms.upload.status");
        r.MapPost("/uploads/{id:guid}/discard", (Guid id, ISender s, CancellationToken ct) =>
            Send(s, new DiscardStagedAssignmentUploadCommand(id), ct))
            .WithMetadata(new RequestSizeLimitAttribute(1024)).WithName("lms.upload.discard");
        r.MapPut("/uploads/{id:guid}", async (Guid id, HttpContext c, ILmsFileTransport files, CancellationToken ct) =>
        {
            if (!string.Equals(c.Request.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
                return Results.Problem(statusCode: 415, title: "نوع بدنه باید application/octet-stream باشد.");
            return Results.Ok(new { data = await files.ReceiveAsync(id, c.Request.Body, c.Request.ContentLength, ct) });
        }).WithMetadata(new RequestSizeLimitAttribute(transportCap)).WithName("lms.upload.transfer");
        r.MapGet("/files/{id:guid}", async (Guid id, HttpContext c, ILmsFileTransport files, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            c.Response.Headers["X-Content-Type-Options"] = "nosniff";
            var file = await files.DownloadAsync(id, ct);
            // Assignment files are downloads even for media types shown inline in the curriculum.
            var inline = !file.ForceAttachment && (file.ContentType is "image/png" or "image/jpeg" or "image/webp" or "image/gif" or
                "application/pdf" or "video/mp4" or "video/webm" or "audio/mpeg" or "audio/wav" or "audio/ogg");
            return Results.File(file.Body, file.ContentType, inline ? null : file.Name,
                lastModified: file.CreatedUtc, enableRangeProcessing: true);
        }).WithName("lms.file.read");
        r.MapPost("/logs/uploads", (LogFilter input, ISender s, CancellationToken ct) => Send(s, new GetUploadLogsQuery(input), ct))
            .RequireAuthorization("PlatformAdmin").WithName("lms.logs.uploads");
        r.MapPost("/logs/security", (LogFilter input, ISender s, CancellationToken ct) => Send(s, new GetSecurityLogsQuery(input), ct))
            .RequireAuthorization("PlatformAdmin").WithName("lms.logs.security");
        r.MapGet("/sms", (ISender s, CancellationToken ct) => Send(s, new GetLmsSmsSettingsQuery(), ct))
            .RequireAuthorization("PlatformAdmin").WithName("lms.sms.read");
        r.MapPost("/sms", (SmsEdit input, ISender s, CancellationToken ct) => Send(s, new SaveLmsSmsSettingsCommand(input), ct))
            .RequireAuthorization("PlatformAdmin").WithName("lms.sms.write");
        var learning = r.MapGroup("/offerings/{id:guid}/learning");
        learning.MapGet("/teacher", (Guid id, ISender s, CancellationToken ct) => Send(s, new GetLearningTeacherQuery(id), ct)).WithName("lms.learning.teacher");
        learning.MapGet("/curriculum", (Guid id, string view, ISender s, CancellationToken ct) => Send(s, new GetLearningCurriculumQuery(id, view), ct)).WithName("lms.learning.curriculum");
        learning.MapGet("/lessons/{lesson:guid}", (Guid id, Guid lesson, string view, ISender s, CancellationToken ct) => Send(s, new GetLearningLessonQuery(id, view, lesson), ct)).WithName("lms.learning.lesson");
        learning.MapGet("/lessons/{lesson:guid}/materials/{key:guid}", (Guid id, Guid lesson, Guid key, string view, ISender s, HttpContext c, CancellationToken ct) =>
        {
            c.Response.Headers.CacheControl = "private, no-store";
            return Send(s, new GetLearningMaterialQuery(id, view, lesson, key), ct);
        }).WithName("lms.learning.material");
        learning.MapPost("/draft", (Guid id, LearningEdit edit, ISender s, CancellationToken ct) => Send(s, new SaveLearningCommand(id, edit), ct)).WithMetadata(new RequestSizeLimitAttribute(1_500_000)).WithName("lms.learning.draft");
        learning.MapPost("/publish", (Guid id, LearningPublish edit, ISender s, CancellationToken ct) => Send(s, new PublishLearningCommand(id, edit), ct)).WithName("lms.learning.publish");
        learning.MapPost("/lessons/{lesson:guid}/completion", (Guid id, Guid lesson, LearningCompletion edit, ISender s, CancellationToken ct) =>
            Send(s, new CompleteLearningLessonCommand(id, lesson, edit.Completed), ct)).WithName("lms.learning.completion");
        r.MapLmsStudio();
        r.MapExamDesign();
        r.MapExamBankManagement();
        r.MapExamAnswerSheet();
        r.MapOnlineClasses();
        r.MapAiAdmin();
        learning.MapTeacherAi();
        learning.MapVideoReminders();
        r.MapCourseSyllabi();
        r.MapOfferingWorkspace();
        return app;
    }
}
