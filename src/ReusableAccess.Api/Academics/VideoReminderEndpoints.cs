using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class VideoReminderEndpoints
{
    internal static void MapVideoReminders(this RouteGroupBuilder learning)
    {
        var r = learning.MapGroup("/reminders");
        r.AddEndpointFilter(async (c, next) => { c.HttpContext.Response.Headers.CacheControl = "private, no-store"; return await next(c); });
        r.MapGet("", async (Guid id, IVideoReminders service, CancellationToken ct) => Results.Ok(new { data = await service.List(id, ct) }))
            .WithName("lms.learning.reminders.list");
        r.MapPost("", async (Guid id, VideoReminderInput input, IVideoReminders service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Save(id, input, ct) })).WithMetadata(new RequestSizeLimitAttribute(8000)).WithName("lms.learning.reminders.save");
        r.MapPost("/{reminder:guid}/remove", async (Guid id, Guid reminder, IVideoReminders service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Remove(id, reminder, ct) })).WithMetadata(new RequestSizeLimitAttribute(1024)).WithName("lms.learning.reminders.remove");
    }
}
