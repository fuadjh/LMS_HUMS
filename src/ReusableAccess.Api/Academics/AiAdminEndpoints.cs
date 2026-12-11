using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class AiAdminEndpoints
{
    internal static void MapAiAdmin(this RouteGroupBuilder lms)
    {
        var ai = lms.MapGroup("/admin/ai").RequireAuthorization("PlatformAdmin");
        ai.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            context.HttpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return await next(context);
        });
        ai.MapGet("/settings", async (IAiAdmin service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Settings(ct) })).WithName("lms.ai.settings.read");
        ai.MapPost("/settings", async (AiAdminSettingsEdit input, IAiAdmin service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Save(input, ct) }))
            .WithMetadata(new RequestSizeLimitAttribute(24_000)).RequireRateLimiting("lms-sensitive").WithName("lms.ai.settings.write");
        ai.MapPost("/chat", async (AiAdminChatInput input, IAiAdmin service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Chat(input, ct) }))
            .WithMetadata(new RequestSizeLimitAttribute(150_000)).RequireRateLimiting("lms-ai").WithName("lms.ai.chat");
    }
}
