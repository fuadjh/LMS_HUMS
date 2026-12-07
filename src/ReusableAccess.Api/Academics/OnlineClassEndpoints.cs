using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class OnlineClassEndpoints
{
    private static async Task<IResult> Result<T>(HttpContext c, Task<T> task)
    {
        c.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { data = await task });
    }
    internal static void MapOnlineClasses(this RouteGroupBuilder lms)
    {
        var settings = lms.MapGroup("/online/settings").RequireAuthorization("PlatformAdmin");
        settings.MapGet("", (HttpContext c, IOnlineClasses service, CancellationToken ct) => Result(c, service.Settings(ct))).WithName("lms.online.settings.read");
        settings.MapPost("", (OnlineSettingsEdit body, HttpContext c, IOnlineClasses service, CancellationToken ct) => Result(c, service.SaveSettings(body, ct))).WithName("lms.online.settings.write").RequireRateLimiting("lms-sensitive");
        settings.MapPost("/test", (HttpContext c, IOnlineClasses service, CancellationToken ct) => Result(c, service.Test(ct))).WithName("lms.online.settings.test").RequireRateLimiting("lms-sensitive");
        lms.MapGet("/online/filters", (HttpContext c, IOnlineClasses service, CancellationToken ct) => Result(c, service.Filters(ct))).WithName("lms.online.filters");
        lms.MapGet("/online/dashboard", (bool? past, Guid? faculty, Guid? major, int? page, HttpContext c, IOnlineClasses service, CancellationToken ct) =>
            Result(c, service.Dashboard(past == true, faculty, major, page ?? 1, ct))).WithName("lms.online.dashboard");
        lms.MapGet("/offerings/{id:guid}/online", (Guid id, string view, HttpContext c, IOnlineClasses service, CancellationToken ct) =>
            Result(c, service.Panel(id, view, ct))).WithName("lms.online.read");
        lms.MapPost("/offerings/{id:guid}/online", (Guid id, HttpContext c, IOnlineClasses service, CancellationToken ct) =>
            Result(c, service.Request(id, ct))).WithName("lms.online.request").RequireRateLimiting("lms-sensitive");
        lms.MapPost("/online/{id:guid}/end", (Guid id, HttpContext c, IOnlineClasses service, CancellationToken ct) =>
            Result(c, service.End(id, ct))).WithName("lms.online.end");
        lms.MapPost("/online/{id:guid}/join", (Guid id, OnlineClassAction body, HttpContext c, IOnlineClasses service, CancellationToken ct) =>
            Result(c, service.Join(id, body.View, ct))).WithName("lms.online.join").RequireRateLimiting("lms-sensitive");
        lms.MapPost("/online/{id:guid}/watch", (Guid id, OnlineClassAction body, HttpContext c, IOnlineClasses service, CancellationToken ct) =>
            Result(c, service.Watch(id, body.View, ct))).WithName("lms.online.watch");
    }
}
