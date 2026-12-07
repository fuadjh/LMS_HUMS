using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class CourseSyllabusEndpoints
{
    private static async Task<IResult> Result<T>(HttpContext context, Task<T> task)
    {
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { data = await task });
    }
    internal static void MapCourseSyllabi(this RouteGroupBuilder group)
    {
        var r = group.MapGroup("/courses/{course:guid}/syllabus");
        r.MapGet("", (Guid course, int? page, HttpContext c, ICourseSyllabi s, CancellationToken ct) => Result(c, s.Manage(course, page ?? 1, ct))).WithName("lms.syllabus.manage");
        r.MapGet("/{version:guid}", (Guid course, Guid version, HttpContext c, ICourseSyllabi s, CancellationToken ct) => Result(c, s.Version(course, version, ct))).WithName("lms.syllabus.version");
        r.MapPost("/preview", (Guid course, SyllabusWorkbookInput input, HttpContext c, ICourseSyllabi s, CancellationToken ct) => Result(c, s.Preview(course, input.MediaId, ct))).WithName("lms.syllabus.preview").RequireRateLimiting("lms-sensitive");
        r.MapPost("/draft", (Guid course, SyllabusWorkbookInput input, HttpContext c, ICourseSyllabi s, CancellationToken ct) => Result(c, s.Stage(course, input.MediaId, ct))).WithName("lms.syllabus.draft").RequireRateLimiting("lms-sensitive");
        r.MapPost("/{version:guid}/publish", (Guid course, Guid version, HttpContext c, ICourseSyllabi s, CancellationToken ct) => Result(c, s.Publish(course, version, ct))).WithName("lms.syllabus.publish");
        group.MapGet("/offerings/{offering:guid}/syllabus", (Guid offering, string view, HttpContext c, ICourseSyllabi s, CancellationToken ct) =>
            Result(c, s.ForOffering(offering, view, ct))).WithName("lms.syllabus.read");
    }
}
