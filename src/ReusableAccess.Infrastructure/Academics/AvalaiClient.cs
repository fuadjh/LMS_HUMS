using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

// One live call per request, no automatic retries, redirects, SDK defaults or provider-error bodies.
internal sealed class AvalaiClient(IHttpClientFactory clients)
{
    private const int ResponseBytes = 1_048_576;

    internal Task<AiAdminChatReply> Chat(AiProviderSetting settings, string key, AiChatMessage[] messages, CancellationToken ct) =>
        Send(settings, key, settings.SystemPrompt, messages, null, ct);

    internal Task<AiAdminChatReply> Suggest(AiProviderSetting settings, string key, string prompt, string document, object format, CancellationToken ct) =>
        Send(settings, key, prompt, [new("user", document)], format, ct);

    private async Task<AiAdminChatReply> Send(AiProviderSetting settings, string key, string systemPrompt,
        AiChatMessage[] messages, object? format, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        var timer = Stopwatch.StartNew();
        var history = new List<object>();
        if (!string.IsNullOrWhiteSpace(systemPrompt)) history.Add(new { role = "system", content = systemPrompt });
        history.AddRange(messages.Select(x => (object)new { role = x.Role, content = x.Content }));
        var body = new Dictionary<string, object>
        {
            ["model"] = settings.Model, ["messages"] = history, ["stream"] = false,
            [settings.TokenLimitField] = settings.MaxOutputTokens
        };
        if (format is not null) { body["response_format"] = format; body["store"] = false; }
        using var request = new HttpRequestMessage(HttpMethod.Post, AiAdminValidation.BaseUrl + "/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = JsonContent.Create(body);
        try
        {
            using var client = clients.CreateClient("LmsAvalai");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode) throw ProviderFailure((int)response.StatusCode);
            if (response.Content.Headers.ContentLength > ResponseBytes) throw BadResponse();
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var bounded = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer, timeout.Token)) != 0)
            {
                if (bounded.Length + read > ResponseBytes) throw BadResponse();
                bounded.Write(buffer, 0, read);
            }
            using var json = JsonDocument.Parse(bounded.ToArray(), new JsonDocumentOptions { MaxDepth = 32 });
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) throw BadResponse();
            var choice = choices[0];
            if (choice.ValueKind != JsonValueKind.Object || !choice.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object ||
                !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(content.GetString()))
                throw new UseCaseException(502, "سرویس متن قابل‌نمایش برنگرداند؛ ممکن است مدل فقط استدلال یا فراخوانی ابزار برگردانده باشد. مدل متنی یا سقف خروجی را بررسی کنید.");
            var text = content.GetString()!;
            var finish = String(choice, "finish_reason", 64);
            // Keep a complete assistant turn for later context; reject an oversized turn rather than silently truncating it.
            if (format is not null && (finish != "stop" ||
                message.TryGetProperty("refusal", out var refusal) && refusal.ValueKind != JsonValueKind.Null ||
                message.TryGetProperty("tool_calls", out var calls) && calls.ValueKind != JsonValueKind.Null &&
                !(calls.ValueKind == JsonValueKind.Array && calls.GetArrayLength() == 0)))
                throw new UseCaseException(502, "پاسخ ساختار کامل نبود یا مدل آن را نپذیرفت؛ محدوده یا تنظیمات مدل را بررسی کنید.");
            if (format is not null && text.Length > 70_000) throw BadResponse();
            if (format is null && text.Length > AiAdminValidation.MaxMessageChars)
                throw new UseCaseException(502, "متن پاسخ بیش از ظرفیت چت آزمایشی بود. سقف توکن خروجی را کاهش دهید؛ ممکن است اعتبار مصرف شده باشد.");
            var usage = root.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object ? u : default;
            var requestId = response.Headers.TryGetValues("avalai-request-id", out var ids) ? ids.FirstOrDefault() : null;
            if (requestId?.Length > 160 || requestId?.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')) == true) requestId = null;
            return new(text, String(root, "model", 160) ?? settings.Model, finish,
                Number(usage, "prompt_tokens"), Number(usage, "completion_tokens"), Number(usage, "total_tokens"), timer.ElapsedMilliseconds, requestId);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new UseCaseException(504, "مهلت پاسخ سرویس تمام شد؛ تکرار خودکار انجام نشد. ممکن است درخواست قبلی اعتبار مصرف کرده باشد."); }
        catch (HttpRequestException)
        { throw new UseCaseException(502, "ارتباط با AvalAI برقرار نشد؛ شبکه، DNS و HTTPS سرور API را بررسی کنید. درخواست خودکار تکرار نشد."); }
        catch (IOException)
        { throw new UseCaseException(502, "دریافت پاسخ کامل نشد؛ درخواست خودکار تکرار نشد و ممکن است اعتبار مصرف شده باشد."); }
        catch (JsonException) { throw BadResponse(); }
    }

    private static int? Number(JsonElement element, string name) => element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var value) && value >= 0 ? value : null;
    private static string? String(JsonElement element, string name, int max) => element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.Length <= max ? text : null;
    private static UseCaseException BadResponse() => new(502, "ساختار یا حجم پاسخ سرویس معتبر نبود؛ تکرار خودکار انجام نشد.");
    private static UseCaseException ProviderFailure(int status) => new(status == 429 ? 429 : 502, status switch
    {
        401 => "AvalAI کلید API را نپذیرفت (401)؛ کلید ذخیره‌شده را بررسی کنید.",
        402 => "اعتبار یا پرداخت حساب AvalAI کافی نیست (402).",
        403 => "کلید یا حساب به مدل انتخابی دسترسی ندارد (403).",
        404 => "مدل یا مسیر در سرویس پیدا نشد (404)؛ شناسهٔ مدل را بررسی کنید.",
        400 or 422 => "درخواست با مدل سازگار نیست؛ نام مدل، پارامتر سقف توکن و پیام سیستمی را بررسی کنید.",
        429 => "محدودیت نرخ یا سهمیهٔ AvalAI فعال شده است (429)؛ کمی بعد دوباره اقدام کنید.",
        >= 300 and < 400 => "سرویس تغییر مسیر داد؛ برای حفاظت کلید، تغییر مسیر دنبال نشد.",
        _ => "سرویس AvalAI خطا برگرداند؛ درخواست خودکار تکرار نشد."
    });
}
