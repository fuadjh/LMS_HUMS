using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

internal static class AiAdminValidation
{
    internal const string BaseUrl = "https://api.avalai.ir/v1";
    internal const int MaxMessages = 21;
    internal const int MaxMessageChars = 4000;
    internal const int MaxTotalChars = 24000;

    internal static void Settings(AiAdminSettingsEdit input)
    {
        if (input.MaxOutputTokens is < 64 or > 4096 || input.TimeoutSeconds is < 10 or > 60 ||
            input.TokenLimitField is not ("max_tokens" or "max_completion_tokens"))
            throw LmsError.Invalid("سقف خروجی ۶۴ تا ۴۰۹۶، زمان انتظار ۱۰ تا ۶۰ ثانیه و نام پارامتر خروجی باید معتبر باشند.");
        var model = input.Model?.Trim() ?? "";
        if (model.Length > 160 || model.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '/' or ':')) ||
            ((input.Enabled || input.TeacherSuggestionsEnabled) && model.Length == 0))
            throw LmsError.Invalid("شناسهٔ مدل متنی را دقیقاً مطابق داشبورد AvalAI وارد کنید.");
        LmsError.Text(input.SystemPrompt, 2000, optional: true);
        if (input.RemoveApiKey && !string.IsNullOrWhiteSpace(input.ApiKey))
            throw LmsError.Invalid("حذف کلید و ثبت کلید تازه را هم‌زمان انتخاب نکنید.");
        if (!string.IsNullOrWhiteSpace(input.ApiKey))
        {
            var key = input.ApiKey.Trim();
            if (key.Length > 1024 || key.Any(c => c < '!' || c > '~'))
                throw LmsError.Invalid("کلید باید بدون فاصله یا پیشوند Bearer و حداکثر ۱۰۲۴ نویسه باشد.");
        }
    }

    internal static AiChatMessage[] Messages(AiAdminChatInput input)
    {
        if (!input.AcceptExternalTransfer)
            throw LmsError.Invalid("ابتدا ارسال متن گفتگو به سرویس بیرونی و احتمال کسر اعتبار را تأیید کنید.");
        if (input.Messages is not { Length: >= 1 and <= MaxMessages } messages || messages.Length % 2 == 0)
            throw LmsError.Invalid("گفتگو باید با پیام کاربر شروع و تمام شود و حداکثر ۱۰ رفت‌وبرگشت قبلی داشته باشد.");
        var total = 0;
        for (var i = 0; i < messages.Length; i++)
        {
            var message = messages[i];
            if (message is null || message.Role != (i % 2 == 0 ? "user" : "assistant") ||
                string.IsNullOrWhiteSpace(message.Content) || message.Content.Length > MaxMessageChars || message.Content.Contains('\0'))
                throw LmsError.Invalid("پیام نامعتبر است؛ هر پیام حداکثر ۴۰۰۰ نویسه و نقش‌ها باید متناوب باشند.");
            total += message.Content.Length;
        }
        if (total > MaxTotalChars) throw LmsError.Invalid("حجم گفتگو بیش از ۲۴۰۰۰ نویسه است؛ گفتگوی تازه شروع کنید.");
        return messages;
    }
}
