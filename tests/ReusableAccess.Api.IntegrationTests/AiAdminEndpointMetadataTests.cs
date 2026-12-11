using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ReusableAccess.Api.Academics;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.IntegrationTests;

public sealed class AiAdminEndpointMetadataTests
{
    [Fact]
    public async Task EveryAiRouteRequiresPlatformAdminAndCostlyChatHasItsOwnRateLimit()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IAiAdmin>(new Uncalled());
        await using var app = builder.Build();
        app.MapGroup("/api/lms").MapAiAdmin();
        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(x => x.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Equal(3, endpoints.Length);
        Assert.All(endpoints, endpoint => Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(), a => a.Policy == "PlatformAdmin"));
        var chat = Assert.Single(endpoints.Where(e => e.RoutePattern.RawText!.EndsWith("/chat", StringComparison.Ordinal)));
        Assert.Equal("lms-ai", chat.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName);
        Assert.NotNull(chat.Metadata.GetMetadata<RequestSizeLimitAttribute>());
    }

    private sealed class Uncalled : IAiAdmin
    {
        public Task<AiAdminSettings> Settings(CancellationToken ct) => throw new InvalidOperationException("Metadata only");
        public Task<AiAdminSettings> Save(AiAdminSettingsEdit input, CancellationToken ct) => throw new InvalidOperationException("Metadata only");
        public Task<AiAdminChatReply> Chat(AiAdminChatInput input, CancellationToken ct) => throw new InvalidOperationException("Metadata only");
    }
}
