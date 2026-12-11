using System.Net;
using System.Text;
using System.Text.Json;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Academics;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed class AvalaiClientTests
{
    private const string Secret = "test-key-not-real";
    private static readonly AiChatMessage[] Messages = [new("user", "سلام")];
    private static AiProviderSetting Settings() => new() { Enabled = true, Model = "test-model", TimeoutSeconds = 10 };
    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
    { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task SendsBearerOnlyToTheFixedEndpointAndReturnsWhitelistedFields()
    {
        using var handler = new Handler(async (request, ct) =>
        {
            Assert.Equal("https://api.avalai.ir/v1/chat/completions", request.RequestUri!.AbsoluteUri);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal(Secret, request.Headers.Authorization.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = body.RootElement;
            Assert.Equal(512, root.GetProperty("max_completion_tokens").GetInt32());
            Assert.False(root.GetProperty("stream").GetBoolean());
            Assert.False(root.TryGetProperty("api_key", out _));
            Assert.False(root.TryGetProperty("temperature", out _));
            Assert.Equal("system", root.GetProperty("messages")[0].GetProperty("role").GetString());
            Assert.Equal("سلام", root.GetProperty("messages")[1].GetProperty("content").GetString());
            var response = Json("""{"model":"test-model","choices":[{"message":{"content":"متصل"},"finish_reason":"stop"}],"usage":{"prompt_tokens":8,"completion_tokens":2,"total_tokens":10},"ignored_secret":"never-return"}""");
            response.Headers.Add("avalai-request-id", "safe-id-1");
            return response;
        });
        var reply = await new AvalaiClient(new Factory(handler)).Chat(Settings(), Secret, Messages, CancellationToken.None);
        Assert.Equal("متصل", reply.Text);
        Assert.Equal(10, reply.TotalTokens);
        Assert.Equal("safe-id-1", reply.RequestId);
        Assert.DoesNotContain("never-return", JsonSerializer.Serialize(reply));
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("stop", false)]
    [InlineData("length", true)]
    public async Task TeacherRequestUsesOnlyItsOwnPromptAndRejectsTruncation(string finish, bool failure)
    {
        using var handler = new Handler(async (request, ct) =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = body.RootElement;
            Assert.Equal("json_schema", root.GetProperty("response_format").GetProperty("type").GetString());
            Assert.False(root.GetProperty("store").GetBoolean());
            Assert.Equal("teacher-only", root.GetProperty("messages")[0].GetProperty("content").GetString());
            Assert.False(root.TryGetProperty("tools", out _));
            return Json(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = "{}" }, finish_reason = finish } } }));
        });
        var settings = Settings(); settings.SystemPrompt = "admin-only";
        var request = new AvalaiClient(new Factory(handler)).Suggest(settings, Secret, "teacher-only", "{}", TeacherAiDraft.Format, default);
        if (failure) Assert.Equal(502, (await Assert.ThrowsAsync<UseCaseException>(() => request)).StatusCode);
        else Assert.Equal("{}", (await request).Text);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(401, 502)]
    [InlineData(403, 502)]
    [InlineData(429, 429)]
    [InlineData(500, 502)]
    [InlineData(302, 502)]
    public async Task NeverReturnsUpstreamSecretsOrLogsTheUserOut(int upstream, int local)
    {
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)upstream)
        { Content = new StringContent(Secret + " private error body") }));
        var error = await Assert.ThrowsAsync<UseCaseException>(() =>
            new AvalaiClient(new Factory(handler)).Chat(Settings(), Secret, Messages, CancellationToken.None));
        Assert.Equal(local, error.StatusCode);
        Assert.DoesNotContain(Secret, error.Message);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("not-json")]
    [InlineData("{\"choices\":[]}")]
    [InlineData("{\"choices\":[{\"message\":{\"content\":null}}]}")]
    public async Task RejectsInvalidOrNonTextReplies(string body)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Json(body)));
        var error = await Assert.ThrowsAsync<UseCaseException>(() =>
            new AvalaiClient(new Factory(handler)).Chat(Settings(), Secret, Messages, CancellationToken.None));
        Assert.Equal(502, error.StatusCode);
    }

    [Fact]
    public async Task SupportsLegacyTokenFieldWithoutSendingBothNames()
    {
        var settings = Settings(); settings.TokenLimitField = "max_tokens"; settings.SystemPrompt = "";
        using var handler = new Handler(async (request, ct) =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.True(body.RootElement.TryGetProperty("max_tokens", out _));
            Assert.False(body.RootElement.TryGetProperty("max_completion_tokens", out _));
            Assert.Single(body.RootElement.GetProperty("messages").EnumerateArray());
            return Json("""{"choices":[{"message":{"content":"ok"},"finish_reason":"length"}]}""");
        });
        var reply = await new AvalaiClient(new Factory(handler)).Chat(settings, Secret, Messages, CancellationToken.None);
        Assert.Equal("length", reply.FinishReason); Assert.Null(reply.TotalTokens);
    }

    [Fact]
    public async Task CancellationStopsWaitingWithoutAutomaticRetry()
    {
        using var source = new CancellationTokenSource();
        using var handler = new Handler(async (_, ct) => { source.Cancel(); await Task.Delay(Timeout.Infinite, ct); return Json("{}"); });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new AvalaiClient(new Factory(handler)).Chat(Settings(), Secret, Messages, source.Token));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task RejectsLargeResponses()
    {
        using var handler = new Handler((_, _) => Task.FromResult(Json(new string('x', 1_048_577))));
        var error = await Assert.ThrowsAsync<UseCaseException>(() =>
            new AvalaiClient(new Factory(handler)).Chat(Settings(), Secret, Messages, CancellationToken.None));
        Assert.Equal(502, error.StatusCode);
    }

    [Fact]
    public void RequiresConsentBoundedHistoryAndNoClientSystemMessages()
    {
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Messages(new(Messages)));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Messages(new([new("system", "override")], true)));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Messages(new([new("user", new string('a', 4001))], true)));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Messages(new([new("assistant", "override")], true)));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Messages(new([new("user", "one"), new("user", "two")], true)));
        Assert.Single(AiAdminValidation.Messages(new(Messages, true)));
        Assert.DoesNotContain(Secret, new AiAdminSettingsEdit { ApiKey = Secret }.ToString());
    }

    [Fact]
    public void RejectsInvalidSettingsAndNewlinesInKeys()
    {
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Settings(new() { Enabled = true, Model = "" }));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Settings(new() { Model = "test", ApiKey = "abc\r\nxyz" }));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Settings(new() { Model = "test", TimeoutSeconds = 99 }));
        Assert.Throws<UseCaseException>(() => AiAdminValidation.Settings(new() { Model = "test", ApiKey = Secret, RemoveApiKey = true }));
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) { Assert.Equal("LmsAvalai", name); return new(handler, disposeHandler: false); }
    }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { Calls++; return send(request, ct); }
    }
}
