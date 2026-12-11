using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class TeacherAiEndpoints
{
    internal static void MapTeacherAi(this RouteGroupBuilder learning)
    {
        // Inherits LMS authentication; each operation independently checks lead authorship for the route offering.
        var ai = learning.MapGroup("/ai-suggestion");
        ai.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(context);
        });
        ai.MapGet("", async (Guid id, ITeacherAi service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Prepare(id, ct) })).WithName("lms.learning.ai.prepare");
        ai.MapPost("/generate", async (Guid id, TeacherAiGenerate input, ITeacherAi service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Generate(id, input, ct) }))
            .WithMetadata(new RequestSizeLimitAttribute(4096)).RequireRateLimiting("lms-ai").WithName("lms.learning.ai.generate");
        ai.MapPost("/apply", async (Guid id, TeacherAiApply input, ITeacherAi service, CancellationToken ct) =>
            Results.Ok(new { data = await service.Apply(id, input, ct) }))
            .WithMetadata(new RequestSizeLimitAttribute(262_144)).RequireRateLimiting("lms-sensitive").WithName("lms.learning.ai.apply");
    }
}
